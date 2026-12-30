using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Base.Extensions;
using Humans.Notifications.Contracts;
using Humans.Roles.Data;
using Humans.Roles.Domain;
using Humans.Users.Contracts;
using Microsoft.Extensions.Localization;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>The description is saved through Roles, whose cache holds it; the run book is in no cache.</summary>
internal sealed class RoleTextService(
    IRoleRepository repository,
    IRoleManagementService roles,
    ISystemRoleService systemRoles,
    IUserService users,
    IAuditLogService audit,
    INotificationEmitter notifications,
    IClock clock,
    IStringLocalizer<RolesResource> localizer,
    ICurrentUserContext caller,
    ILogger<RoleTextService> logger) : IRoleTextService
{
    public async Task<RoleTextsView> GetAsync(Guid roleId, CancellationToken ct = default) =>
        await FindAsync(roleId, ct) is { } found ? await ViewAsync(found.Role, ct) : RoleTextsView.Nothing;

    public async Task<string?> SaveAsync(Guid roleId, RoleText kind, string? text, CancellationToken ct = default) =>
        await FindAsync(roleId, ct) is { } found
            ? await SaveAsync(found.Role, found.Owner, kind, RoleTexts.Clean(kind, text, localizer), "Changed", ct)
            : localizer["Roles_Refusal_NoRole"].Value;

    public async Task<IReadOnlyList<RoleTextVersion>?> GetHistoryAsync(Guid roleId, RoleText kind, CancellationToken ct = default)
    {
        if (await FindAsync(roleId, ct) is not { } found || !(await ViewAsync(found.Role, ct)).CanReadHistory(kind))
            return null;
        return [.. (await repository.GetTextVersionsAsync(roleId, ct)).Where(v => v.Kind == kind).OrderByDescending(v => v.SavedAt)];
    }

    public async Task<string?> RestoreAsync(Guid roleId, Guid versionId, CancellationToken ct = default)
    {
        if (await FindAsync(roleId, ct) is not { } found)
            return localizer["Roles_Refusal_NoRole"].Value;
        var version = (await repository.GetTextVersionsAsync(roleId, ct)).FirstOrDefault(v => v.Id == versionId);
        return version is null
            ? localizer["Roles_Refusal_NoVersion"].Value
            : await SaveAsync(found.Role, found.Owner, version.Kind, version.Text, "Restored an earlier version of", ct);
    }

    private async Task<string?> SaveAsync(Role role, OwnerView owner, RoleText kind, string? text, string what, CancellationToken ct)
    {
        if (!(await ViewAsync(role, ct)).CanEdit(kind))
            return localizer["Roles_Refusal_NotAllowed"].Value;
        if (text?.Length > RoleTexts.MaxLength(kind))
            return localizer["Roles_Refusal_TextTooLong", RoleTexts.MaxLength(kind)].Value;
        var userId = caller.RequireUserId();
        var versions = await RoleTexts.ChangeAsync(repository, role, kind, text, userId, clock.GetCurrentInstant(), ct);
        if (versions.Count == 0)
            return null;

        if (kind == RoleText.RunBook)
            await repository.SaveTextAsync(versions, ct);
        else
            await roles.ChangeDescriptionAsync(versions, ct);
        ct = CancellationToken.None; // stored: its audit and notice must follow

        await audit.LogAsync(
            kind == RoleText.RunBook ? RolesAuditActions.RunBookChanged : RolesAuditActions.DescriptionChanged,
            RoleService.AuditSubjectType, role.Id,
            $"{what} the {(kind == RoleText.RunBook ? "run book" : "description")} of role '{role.Name}' on {owner.Name}",
            targetId: owner.Owner.Id, targetType: owner.Owner.Kind);
        if (kind == RoleText.Description && !await roles.CanTouchAsync(owner.Owner, role.IsCoordinator, ct))
            await TellCoordinatorsAsync(role, owner, userId);
        return null;
    }

    /// <summary>Best effort: the change is stored, and its history shows it.</summary>
    private async Task TellCoordinatorsAsync(Role role, OwnerView owner, Guid changedBy)
    {
        try
        {
            foreach (var coordinator in await roles.GetContactsAsync(owner.Owner, except: changedBy))
            {
                using var culture = new CultureScope((await users.GetUserInfoAsync(coordinator))?.PreferredLanguage, logger);
                await notifications.SendAsync(
                    RolesNotificationSources.RoleDescriptionChanged,
                    NotificationClass.Informational,
                    NotificationPriority.Normal,
                    localizer["Roles_Notification_DescriptionChanged", role.Name, owner.Name].Value,
                    [coordinator],
                    actionUrl: $"{owner.PathTo(role.CustomSlug ?? role.Slug)}/History/{RoleText.Description}",
                    actionLabel: localizer["Roles_Notification_SeeChanges"].Value);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to notify about the changed description of role {RoleId}", role.Id);
        }
    }

    private async Task<RoleTextsView> ViewAsync(Role role, CancellationToken ct)
    {
        var userId = caller.RequireUserId();
        var owner = new Owner(role.OwnerKind, role.OwnerId);
        var holds = role.Assignments.Any(a => a.UserId == userId);
        var manages = await roles.CanManageAsync(owner, userId, ct);
        var reads = holds || manages || (await systemRoles.GetActiveForUserAsync(userId, ct))
            .Any(r => string.Equals(r.RoleName, RoleNames.Board, StringComparison.Ordinal));
        if (!reads)
            return RoleTextsView.Nothing;

        return new(
            CanReadRunBook: true,
            CanEditRunBook: holds || manages,
            CanEditDescription: holds || await roles.CanTouchAsync(owner, role.IsCoordinator, ct),
            role.RunBook,
            role.RunBookUpdatedAt,
            role.Assignments.Where(a => a.LastDay is not null).ToDictionary(a => a.UserId, a => a.LastDay!.Value));
    }

    /// <summary>Null as well for an owner without run books, or one that is no longer active: its roles have no page.</summary>
    private async Task<(Role Role, OwnerView Owner)?> FindAsync(Guid roleId, CancellationToken ct)
    {
        var role = (await repository.GetAllAsync(ct)).FirstOrDefault(r => r.Id == roleId);
        if (role is null || !RoleTexts.AreKeptFor(role.OwnerKind))
            return null;
        var owner = (await roles.GetOwnersAsync(ct)).FirstOrDefault(o => o.Owner == new Owner(role.OwnerKind, role.OwnerId));
        return owner is { IsActive: true } ? (role, owner) : null;
    }
}
