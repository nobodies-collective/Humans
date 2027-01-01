using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Email.Contracts;
using Humans.Roles.Contracts;
using Humans.Roles.Data;
using Humans.Roles.Domain;
using Humans.Users.Contracts;
using Microsoft.Extensions.Localization;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>Emptying a place goes through Roles, so its cache and email group follow.</summary>
internal sealed class RoleStepDownService(
    IRoleRepository repository,
    IRoleManagementService roles,
    ISystemRoleService systemRoles,
    IUserService users,
    IAuditLogService audit,
    IEmailService email,
    RolesEmails emails,
    IClock clock,
    IOrgTimeZone orgTimeZone,
    IStringLocalizer<RolesResource> localizer,
    ICurrentUserContext caller,
    ILogger<RoleStepDownService> logger) : IRoleStepDownService
{
    /// <summary>How far ahead a last day may be.</summary>
    internal const int LongestNoticeMonths = 2;

    public async Task<string?> StepDownAsync(
        Guid roleId, LocalDate lastDay, Guid? suggestedUserId, string? runBook, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        var role = (await repository.GetAllAsync(ct)).FirstOrDefault(r => r.Id == roleId);
        if (role is null)
            return Refusal("Roles_Refusal_NoRole");
        if (role.Assignments.FirstOrDefault(a => a.UserId == userId) is not { } place)
            return Refusal("Roles_Refusal_NotYours");
        if (!RoleTexts.AreKeptFor(role.OwnerKind))
            return Refusal("Roles_Refusal_TeamRolesOnly");
        if (place.LastDay is not null)
            return Refusal("Roles_Refusal_AlreadySteppingDown");
        var today = clock.TodayIn(orgTimeZone.Zone);
        if (lastDay < today || lastDay > today.PlusMonths(LongestNoticeMonths))
            return Refusal("Roles_Refusal_StopDate");
        var suggested = suggestedUserId is { } id ? await users.GetUserInfoAsync(id, ct) : null;
        if (suggestedUserId is not null && (suggested is null || suggested.Id == userId))
            return Refusal("Roles_Refusal_NoPerson");
        var text = RoleTexts.Clean(RoleText.RunBook, runBook, localizer);
        if (text?.Length > Role.RunBookMaxLength)
            return localizer["Roles_Refusal_TextTooLong", Role.RunBookMaxLength].Value;

        var versions = await RoleTexts.ChangeAsync(repository, role, RoleText.RunBook, text, userId, clock.GetCurrentInstant(), ct);
        if (!await repository.SetLastDayAsync(roleId, userId, lastDay, versions, ct))
            return Refusal("Roles_Refusal_NotYours");
        ct = CancellationToken.None; // stored: its audit, emails and sync request must follow

        var info = RoleService.ToInfo(role);
        var owner = await FindOwnerAsync(info, ct);
        if (versions.Count > 0)
            await LogAsync(RolesAuditActions.RunBookChanged, info, owner, userId, "Changed the run book on stepping down from role");
        await LogAsync(RolesAuditActions.StepDown, info, owner, userId, $"Stepping down after {lastDay.ToInvariantDate()} from role");
        if (lastDay == today)
            await roles.VacateAsync(userId, [roleId], "Stepped down from", ct);
        await AnnounceStepDownAsync(info, owner, userId, lastDay, suggested?.BurnerName, ct);
        return null;
    }

    public async Task<string?> KeepRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        var role = (await repository.GetAllAsync(ct)).FirstOrDefault(r => r.Id == roleId);
        if (role?.Assignments.FirstOrDefault(a => a.UserId == userId) is not { } place)
            return Refusal("Roles_Refusal_NotYours");
        if (place.LastDay is null)
            return null;
        if (!await repository.SetLastDayAsync(roleId, userId, lastDay: null, [], ct))
            return Refusal("Roles_Refusal_NotYours");

        var info = RoleService.ToInfo(role);
        await LogAsync(RolesAuditActions.StepDownCancelled, info, await FindOwnerAsync(info, CancellationToken.None), userId, "Keeps role");
        return null;
    }

    public async Task LeaveAsync(Owner owner, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        var held = (await roles.GetRolesAsync(ct))
            .Where(r => r.Owner == owner && r.Holders.Any(h => h.UserId == userId))
            .ToList();
        if (held.Count == 0)
            return;

        await roles.VacateAsync(userId, [.. held.Select(r => r.Id)], "Left the team, and with it", ct);

        foreach (var role in held)
        {
            await AnnounceStepDownAsync(role, await FindOwnerAsync(role, CancellationToken.None), userId,
                clock.TodayIn(orgTimeZone.Zone), suggested: null, CancellationToken.None);
        }
    }

    public async Task RunDailyAsync(CancellationToken ct = default)
    {
        var today = clock.TodayIn(orgTimeZone.Zone);
        foreach (var place in (await repository.GetAllAsync(ct)).SelectMany(r => r.Assignments).Where(a => a.LastDay < today))
        {
            ct.ThrowIfCancellationRequested();
            // One place's failure isn't the pass's.
            try
            {
                await roles.VacateAsync(place.UserId, [place.RoleId], "Stepped down from", ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogError(ex, "The daily roles pass failed to free role {RoleId} from {UserId}", place.RoleId, place.UserId);
            }
        }
    }

    public async Task OnAssignedAsync(RoleInfo role, Guid userId, CancellationToken ct = default)
    {
        if (!RoleTexts.AreKeptFor(role.Owner.Kind))
            return;
        var owner = await FindOwnerAsync(role, ct);
        await SendAsync(userId, to => emails.NewRole(to, role.Name, owner.Name, owner.PathTo(role.CustomSlug ?? role.Slug)));
    }

    /// <summary>Whoever can fill the role, so they can look for someone: never the one leaving.</summary>
    private async Task AnnounceStepDownAsync(
        RoleInfo role, OwnerView owner, Guid leavingUserId, LocalDate lastDay, string? suggested, CancellationToken ct)
    {
        var rolesAdmins = await systemRoles.GetActiveUserIdsInRoleAsync(RolesSystemRoles.RolesAdmin, ct);
        var readers = role.IsCoordinator
            ? [.. rolesAdmins, .. role.Holders.Select(h => h.UserId)]
            : await roles.GetContactsAsync(role.Owner, except: leavingUserId, ct);
        if (readers.Count == 0)
            readers = rolesAdmins;

        var leaving = (await users.GetUserInfoAsync(leavingUserId, ct))!.BurnerName;
        foreach (var reader in readers.Distinct().Where(id => id != leavingUserId))
        {
            await SendAsync(reader, to => emails.SteppingDown(
                to, leaving, role.Name, owner.Name, lastDay, owner.PathTo(role.CustomSlug ?? role.Slug), suggested));
        }
    }

    /// <summary>Best effort: the change is stored, and the role's page shows it.</summary>
    private async Task SendAsync(Guid userId, Func<EmailTo, EmailMessage> build)
    {
        try
        {
            if (await users.GetUserInfoAsync(userId) is { } person)
                await email.SendAsync(build(new(person.Id, person.Email!, person.BurnerName, person.PreferredLanguage)));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to queue a roles email for {UserId}", userId);
        }
    }

    private Task LogAsync(AuditActionDefinition action, RoleInfo role, OwnerView owner, Guid userId, string what) =>
        audit.LogAsync(action, RoleService.AuditSubjectType, role.Id, $"{what} '{role.Name}' on {owner.Name}",
            targetId: userId, targetType: AuditSubjectTypes.User);

    private async Task<OwnerView> FindOwnerAsync(RoleInfo role, CancellationToken ct) =>
        (await roles.GetOwnersAsync(ct)).First(o => o.Owner == role.Owner);

    private string Refusal(string key) => localizer[key].Value;
}
