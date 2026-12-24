using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Gdpr.Contracts;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using Humans.Tickets.Data;
using Humans.Users.Contracts;
using NodaTime;

namespace Humans.Tickets.Services;

internal sealed class EventParticipationService(
    IEventParticipationRepository repo,
    ITicketService tickets,
    ISettingsService settingsService,
    IAuditLogService audit,
    IClock clock,
    ILogger<EventParticipationService> logger)
    : IEventParticipationManagement, IUserDataContributor, IUserMerge
{
    internal const string EventParticipationsSlice = "EventParticipations";

    public async Task<bool> DeclareNotAttendingAsync(Guid userId, Guid eventSettingsId, CancellationToken ct = default)
    {
        await FindEventAsync(eventSettingsId, ct);
        var written = await repo.UpsertAsync(
            userId, eventSettingsId, ParticipationStatus.NotAttending, ParticipationSource.UserDeclared,
            declaredAt: clock.GetCurrentInstant(), checkedInAt: null, ct);

        if (!written)
        {
            logger.LogWarning(
                "Cannot declare NotAttending for user {UserId} event {EventSettingsId} — already Attended",
                userId, eventSettingsId);
            return false;
        }

        logger.LogInformation("User {UserId} declared NotAttending for event {EventSettingsId}", userId, eventSettingsId);
        return true;
    }

    public async Task<bool> UndoNotAttendingAsync(Guid userId, Guid eventSettingsId, CancellationToken ct = default)
    {
        await FindEventAsync(eventSettingsId, ct);
        var current = (await repo.GetByUserIdAsync(userId, ct))
            .FirstOrDefault(p => p.EventSettingsId == eventSettingsId);
        if (current is not { Status: ParticipationStatus.NotAttending, Source: ParticipationSource.UserDeclared })
        {
            logger.LogWarning(
                "Cannot undo NotAttending for user {UserId} event {EventSettingsId} — status is {Status} from {Source}",
                userId, eventSettingsId, current?.Status, current?.Source);
            return false;
        }

        var removed = await repo.ClearAsync(userId, eventSettingsId, ParticipationSource.UserDeclared, ct);
        if (removed)
            logger.LogInformation(
                "User {UserId} undid NotAttending declaration for event {EventSettingsId}", userId, eventSettingsId);
        return removed;
    }

    public async Task RecordParticipationAsync(
        Guid userId, Guid eventSettingsId, ParticipationStatus status, Instant? checkedInAt,
        CancellationToken ct = default)
    {
        await FindEventAsync(eventSettingsId, ct);
        await repo.UpsertAsync(
            userId, eventSettingsId, status, ParticipationSource.TicketSync,
            declaredAt: null, checkedInAt, ct);
    }

    public async Task<bool> UndoCheckInAsync(Guid userId, Guid eventSettingsId, CancellationToken ct = default)
    {
        await FindEventAsync(eventSettingsId, ct);
        return await repo.UndoCheckInAsync(userId, eventSettingsId, ct);
    }

    public async Task RemoveTicketSyncParticipationAsync(Guid userId, Guid eventSettingsId, CancellationToken ct = default)
    {
        await FindEventAsync(eventSettingsId, ct);
        await repo.ClearAsync(userId, eventSettingsId, ParticipationSource.TicketSync, ct);
    }

    public async Task<int> BackfillParticipationsAsync(
        Guid eventSettingsId, IReadOnlyList<(Guid UserId, ParticipationStatus Status)> entries, Guid actorUserId,
        CancellationToken ct = default)
    {
        var evt = await FindEventAsync(eventSettingsId, ct);
        var changed = await repo.BackfillAsync(eventSettingsId, entries, ct);
        foreach (var (userId, status) in changed)
        {
            await audit.LogAsync(TicketsAuditActions.ParticipationBackfilled, AuditSubjectTypes.User, userId,
                $"Recorded {status} participation for {evt.EventName} from admin backfill.", actorUserId);
        }

        logger.LogInformation(
            "Backfilled {Count} participation records for event {EventSettingsId}", changed.Count, eventSettingsId);
        return changed.Count;
    }

    /// <summary>Throws when the event does not exist: callers pass an event they already resolved.</summary>
    private async Task<EventSettingsInfo> FindEventAsync(Guid eventSettingsId, CancellationToken ct)
    {
        var events = await settingsService.GetAllEventSettingsAsync(ct);
        return events.FirstOrDefault(e => e.Id == eventSettingsId)
            ?? throw new InvalidOperationException($"Event {eventSettingsId} does not exist.");
    }

    public async Task ReassignAsync(
        Guid mergedFromUserId, Guid mergedToUserId, Guid actorUserId, Instant now, CancellationToken ct)
    {
        _ = actorUserId;
        _ = now;
        await repo.ReassignAsync(mergedFromUserId, mergedToUserId, ct);
    }

    public async Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct)
    {
        var rows = await tickets.GetParticipationsAsync(userId, ct);
        var events = (await settingsService.GetAllEventSettingsAsync(ct)).ToDictionary(e => e.Id);
        return
        [
            new UserDataSlice(EventParticipationsSlice, rows.OrderBy(ep => events[ep.EventSettingsId].GateOpeningDate).Select(ep => new
            {
                events[ep.EventSettingsId].Year,
                Event = events[ep.EventSettingsId].EventName,
                ep.EventSettingsId,
                Status = ep.Status.ToString(),
                Source = ep.Source.ToString(),
                DeclaredAt = ep.DeclaredAt.ToIso8601(),
                CheckedInAt = ep.CheckedInAt.ToIso8601(),
            }).ToList()),
        ];
    }

    // Retained as Users declared it: Users' erasure never touched these rows either.
    private static readonly IReadOnlyDictionary<string, string?> Erasure =
        new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [EventParticipationsSlice] =
                "Retained: the year and status of each participation, keyed to the tombstoned " +
                "user id, is the association's register of who was a member in which year — " +
                "Ley Orgánica 1/2002 Art. 14, GDPR Art. 17(3)(b). It carries no identity fields.",
        };

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => Erasure;

    /// <summary>Nothing to erase: the slice is retained (see <see cref="ErasureDeclaration"/>).</summary>
    public Task EraseForUserAsync(Guid userId, CancellationToken ct) => Task.CompletedTask;
}
