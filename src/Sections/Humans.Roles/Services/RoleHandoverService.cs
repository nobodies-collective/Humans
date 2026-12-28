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

/// <summary>Stepping down and handing over. Emptying a place goes through Roles, so its cache and email group follow.</summary>
internal sealed class RoleHandoverService(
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
    ILogger<RoleHandoverService> logger) : IRoleHandoverService
{
    private const int LongestNoticeMonths = 2;
    private static readonly Duration[] NoteReminders = [Duration.FromDays(7), Duration.FromDays(14)];

    public async Task<HandoverResult> StepDownAsync(Guid roleId, LocalDate stopsOn, Guid? suggestedUserId, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        var role = (await roles.GetRolesAsync(ct)).FirstOrDefault(r => r.Id == roleId);
        if (role is null)
            return RefuseHandover("Roles_Refusal_NoRole");
        if (role.Holders.All(h => h.UserId != userId))
            return RefuseHandover("Roles_Refusal_NotYours");
        if ((await repository.GetHandoversAsync(ct)).Any(h => h.RoleId == roleId && h.UserId == userId && h.FreedAt is null))
            return RefuseHandover("Roles_Refusal_AlreadySteppingDown");
        var today = clock.TodayIn(orgTimeZone.Zone);
        if (stopsOn < today || stopsOn > today.PlusMonths(LongestNoticeMonths))
            return RefuseHandover("Roles_Refusal_StopDate");
        if (suggestedUserId is { } suggested)
        {
            suggestedUserId = (await users.GetUserInfoAsync(suggested, ct))?.Id;
            if (suggestedUserId is null || suggestedUserId == userId)
                return RefuseHandover("Roles_Refusal_NoPerson");
        }

        var handover = NewHandover(roleId, userId, stopsOn);
        handover.SuggestedUserId = suggestedUserId;
        await repository.AddHandoverAsync(handover, ct);
        ct = CancellationToken.None; // stored: its audit, emails and sync request must follow

        var owner = await FindOwnerAsync(role, ct);
        await LogAsync(RolesAuditActions.StepDown, role, owner, userId, $"Stepping down on {stopsOn.ToInvariantDate()} from role");
        if (stopsOn == today)
            await roles.VacateAsync(userId, [role.Id], [], "Stepped down from", ct);
        await AnnounceStepDownAsync(role, owner, handover, ct);

        return new(handover.Id);
    }

    public async Task LeaveAsync(Owner owner, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        var held = (await roles.GetRolesAsync(ct))
            .Where(r => r.Owner == owner && r.Holders.Any(h => h.UserId == userId))
            .ToList();
        if (held.Count == 0)
            return;

        var steppingDown = (await repository.GetHandoversAsync(ct))
            .Where(h => h.UserId == userId && h.FreedAt is null)
            .Select(h => h.RoleId)
            .ToHashSet();
        var opened = held
            .Where(r => !steppingDown.Contains(r.Id))
            .Select(r => (Role: r, Handover: NewHandover(r.Id, userId, clock.TodayIn(orgTimeZone.Zone), freedAt: clock.GetCurrentInstant())))
            .ToList();
        await roles.VacateAsync(userId, [.. held.Select(r => r.Id)], [.. opened.Select(o => o.Handover)], "Left the team, and with it", ct);

        foreach (var (role, handover) in opened)
            await AnnounceStepDownAsync(role, await FindOwnerAsync(role, CancellationToken.None), handover, CancellationToken.None);
    }

    public async Task<HandoverResult> KeepRoleAsync(Guid handoverId, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (await FindHandoverAsync(handoverId, ct) is not { } found || found.Handover.UserId != userId)
            return RefuseHandover("Roles_Refusal_NoHandover");
        if (found.Handover.FreedAt is not null)
            return RefuseHandover("Roles_Refusal_AlreadyLeft");

        await repository.DeleteHandoverAsync(handoverId, ct);
        await LogAsync(RolesAuditActions.StepDownCancelled, found.Role, userId, "Keeps role");
        return new(handoverId);
    }

    public async Task<IReadOnlyList<HandoverView>> GetHandoversAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        var handovers = await repository.GetHandoversAsync(ct);
        if (handovers.Count == 0)
            return [];

        var byId = (await roles.GetRolesAsync(ct)).ToDictionary(r => r.Id);
        var manages = new Dictionary<Owner, (bool Any, bool Coordinators)>();
        var views = new List<HandoverView>();
        foreach (var handover in handovers.OrderBy(h => h.CompletedAt is not null).ThenByDescending(h => h.StartedAt))
        {
            var role = byId[handover.RoleId];
            if (!manages.TryGetValue(role.Owner, out var may))
            {
                manages[role.Owner] = may = (
                    await roles.CanTouchAsync(role.Owner, coordinatorRole: false, ct),
                    await roles.CanTouchAsync(role.Owner, coordinatorRole: true, ct));
            }
            var isMine = handover.UserId == userId;
            var next = NextPeople(role, handover);
            var isNext = next.Contains(userId);
            if (!isMine && !isNext && !may.Any)
                continue;

            var canClose = role.IsCoordinator ? may.Coordinators : may.Any;
            views.Add(new HandoverView(
                handover.Id,
                role,
                handover.UserId,
                handover.StopsOn,
                handover.FreedAt is not null,
                StateOf(handover, next),
                new(handover.InProgress, handover.WhereThingsAre, handover.WhoToTalkTo, handover.WishIdKnown),
                next,
                handover.TalkDeclinedAt is not null,
                isMine || canClose ? handover.SuggestedUserId : null,
                isMine,
                isNext,
                canClose && !isMine));
        }

        return views;
    }

    public async Task<HandoverResult> SaveNoteAsync(Guid handoverId, HandoverNote note, bool finish, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (await FindHandoverAsync(handoverId, ct) is not { } found || found.Handover.UserId != userId)
            return RefuseHandover("Roles_Refusal_NoHandover");
        var (role, handover) = found;
        if (handover.CompletedAt is not null)
            return RefuseHandover("Roles_Refusal_HandoverDone");
        if (note.Answers.Any(a => a?.Trim().Length > RoleHandover.AnswerMaxLength))
            return RefuseHandover("Roles_Refusal_NoteTooLong");
        var empty = note.Answers.All(string.IsNullOrWhiteSpace);
        if (empty && (finish || handover.NoteFinishedAt is not null))
            return RefuseHandover("Roles_Refusal_EmptyNote");

        handover.InProgress = Answer(note.InProgress);
        handover.WhereThingsAre = Answer(note.WhereThingsAre);
        handover.WhoToTalkTo = Answer(note.WhoToTalkTo);
        handover.WishIdKnown = Answer(note.WishIdKnown);
        var finishedNow = finish && handover.NoteFinishedAt is null;
        if (finishedNow)
            handover.NoteFinishedAt = clock.GetCurrentInstant();
        await repository.UpdateHandoverAsync(handover, ct);

        if (finishedNow)
        {
            await LogAsync(RolesAuditActions.HandoverNoteFinished, role, userId, "Finished the handover note for role");
            var next = NextPeople(role, handover);
            if (next.Count > 0)
                await InviteToTalkAsync(role, handover, next);
        }

        return new(handoverId);
    }

    public async Task<HandoverResult> CompleteHandoverAsync(Guid handoverId, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (await FindHandoverAsync(handoverId, ct) is not { } found)
            return RefuseHandover("Roles_Refusal_NoHandover");
        var (role, handover) = found;
        var next = NextPeople(role, handover);
        var isTheirs = handover.UserId == userId || (next.Contains(userId) && StateOf(handover, next) == HandoverState.Talk);
        if (!isTheirs && !await roles.CanTouchAsync(role.Owner, role.IsCoordinator, ct))
            return RefuseHandover("Roles_Refusal_NoHandover");
        if (handover.CompletedAt is not null)
            return RefuseHandover("Roles_Refusal_HandoverDone");

        await CompleteAsync(role, handover, ct);
        return new(handoverId);
    }

    public async Task<HandoverResult> DeclineTalkAsync(Guid handoverId, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (await FindHandoverAsync(handoverId, ct) is not { } found || found.Handover.UserId != userId)
            return RefuseHandover("Roles_Refusal_NoHandover");
        var (role, handover) = found;
        if (handover.CompletedAt is not null)
            return RefuseHandover("Roles_Refusal_HandoverDone");
        if (handover.NoteFinishedAt is null)
            return RefuseHandover("Roles_Refusal_EmptyNote");

        handover.TalkDeclinedAt = clock.GetCurrentInstant();
        await repository.UpdateHandoverAsync(handover, ct);
        await LogAsync(RolesAuditActions.HandoverTalkDeclined, role, userId, "Can't have the handover chat for role");
        return new(handoverId);
    }

    public async Task RunDailyAsync(CancellationToken ct = default)
    {
        var today = clock.TodayIn(orgTimeZone.Zone);
        var now = clock.GetCurrentInstant();
        var byId = (await roles.GetRolesAsync(ct)).ToDictionary(r => r.Id);
        foreach (var handover in await repository.GetHandoversAsync(ct))
        {
            ct.ThrowIfCancellationRequested();
            // One handover's failure isn't the pass's.
            try
            {
                var role = byId[handover.RoleId];
                if (handover.FreedAt is null && handover.StopsOn <= today)
                {
                    await roles.VacateAsync(handover.UserId, [role.Id], [], "Stepped down from", ct);
                    handover.FreedAt = now;
                }

                var due = NoteReminders.Count(after => handover.StartedAt + after <= now);
                if (handover is { NoteFinishedAt: null, CompletedAt: null } && handover.RemindersSent < due)
                {
                    handover.RemindersSent = due;
                    await repository.UpdateHandoverAsync(handover, ct);
                    var owner = await FindOwnerAsync(role, ct);
                    await SendAsync(handover.UserId, to => emails.NoteReminder(to, role.Name, owner.Name, handover.Id));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogError(ex, "The daily roles pass failed for handover {HandoverId}", handover.Id);
            }
        }
    }

    public async Task OnAssignedAsync(RoleInfo role, Guid userId, CancellationToken ct = default)
    {
        foreach (var handover in (await repository.GetHandoversAsync(ct)).Where(h => h.RoleId == role.Id && h.CompletedAt is null))
        {
            if (handover.UserId == userId)
                await CompleteAsync(role, handover, ct);
            else if (handover.NoteFinishedAt is not null && NextPeople(role, handover) is [var first] && first == userId)
                await InviteToTalkAsync(role, handover, [userId]);
        }
    }

    private async Task CompleteAsync(RoleInfo role, RoleHandover handover, CancellationToken ct)
    {
        handover.CompletedAt = clock.GetCurrentInstant();
        await repository.UpdateHandoverAsync(handover, ct);
        await LogAsync(RolesAuditActions.HandoverCompleted, role, handover.UserId, "Handover done for role");
    }

    /// <summary>Whoever can fill the role, so they can look for someone: never the one leaving.</summary>
    private async Task AnnounceStepDownAsync(RoleInfo role, OwnerView owner, RoleHandover handover, CancellationToken ct)
    {
        var rolesAdmins = await systemRoles.GetActiveUserIdsInRoleAsync(RolesSystemRoles.RolesAdmin, ct);
        var readers = role.IsCoordinator
            ? [.. rolesAdmins, .. NextPeople(role, handover)]
            : await roles.GetContactsAsync(role.Owner, except: handover.UserId, ct);
        if (readers.Count == 0)
            readers = rolesAdmins;

        var leaving = (await users.GetUserInfoAsync(handover.UserId, ct))!.BurnerName;
        var path = $"/Roles/{role.Owner.Kind}/{owner.Key}/{role.CustomSlug ?? role.Slug}";
        foreach (var reader in readers.Distinct().Where(id => id != handover.UserId))
            await SendAsync(reader, to => emails.SteppingDown(to, leaving, role.Name, owner.Name, handover.StopsOn, path));
    }

    private async Task InviteToTalkAsync(RoleInfo role, RoleHandover handover, IReadOnlyList<Guid> next)
    {
        var owner = await FindOwnerAsync(role, CancellationToken.None);
        var previous = (await users.GetUserInfoAsync(handover.UserId))!.BurnerName;
        if (handover.TalkDeclinedAt is null)
            await SendAsync(handover.UserId, to => emails.TalkToNext(to, role.Name, owner.Name, handover.Id));
        foreach (var person in next)
            await SendAsync(person, to => emails.TalkToPrevious(to, previous, role.Name, owner.Name, handover.Id));
    }

    /// <summary>Best effort: the change is stored, and the dashboard shows it too.</summary>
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

    private async Task LogAsync(AuditActionDefinition action, RoleInfo role, Guid userId, string what) =>
        await LogAsync(action, role, await FindOwnerAsync(role, CancellationToken.None), userId, what);

    private Task LogAsync(AuditActionDefinition action, RoleInfo role, OwnerView owner, Guid userId, string what) =>
        audit.LogAsync(action, RoleService.AuditSubjectType, role.Id, $"{what} '{role.Name}' on {owner.Name}",
            targetId: userId, targetType: AuditSubjectTypes.User);

    private async Task<OwnerView> FindOwnerAsync(RoleInfo role, CancellationToken ct) =>
        (await roles.GetOwnersAsync(ct)).First(o => o.Owner == role.Owner);

    private async Task<(RoleInfo Role, RoleHandover Handover)?> FindHandoverAsync(Guid handoverId, CancellationToken ct) =>
        (await repository.GetHandoversAsync(ct)).FirstOrDefault(h => h.Id == handoverId) is { } handover
            ? ((await roles.GetRolesAsync(ct)).First(r => r.Id == handover.RoleId), handover)
            : null;

    private RoleHandover NewHandover(Guid roleId, Guid userId, LocalDate stopsOn, Instant? freedAt = null) => new()
    {
        Id = Guid.NewGuid(),
        RoleId = roleId,
        UserId = userId,
        StartedAt = clock.GetCurrentInstant(),
        StopsOn = stopsOn,
        FreedAt = freedAt,
    };

    private static List<Guid> NextPeople(RoleInfo role, RoleHandover handover) =>
        [.. role.Holders.Select(h => h.UserId).Where(id => id != handover.UserId)];

    private static HandoverState StateOf(RoleHandover handover, List<Guid> next) =>
        handover.CompletedAt is not null ? HandoverState.Done
        : handover.NoteFinishedAt is null ? HandoverState.NoteMissing
        : next.Count == 0 ? HandoverState.Waiting
        : HandoverState.Talk;

    private static string? Answer(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private HandoverResult RefuseHandover(string key) => new(Refusal: localizer[key].Value);
}
