using Humans.Audit.Contracts;
using Humans.Base.Attributes;
using Humans.Base.Interfaces;
using Humans.Gate.Data;
using Humans.Gate.Domain;
using Humans.Tickets.Contracts;
using NodaTime;

namespace Humans.Gate.Services.Demo;

/// <summary>
/// The demo story's scans, stored with the time and verdict they carry: the gate itself decides on the server's clock,
/// so it cannot make a past arrival. Checks no permission: only the demo story may call it.
/// </summary>
[InternalContract]
internal interface IGateDemoWrites : IApplicationService
{
    Task<IReadOnlySet<Guid>> GetScanIdsAsync(CancellationToken ct = default);

    /// <summary>
    /// A standing admit also marks the guest as attended, as at the gate. Safe to repeat after a cut-off: a scan already
    /// stored under this id is kept, and its guest is marked from it.
    /// </summary>
    Task RecordAsync(GateScanEvent scan, Guid eventSettingsId, CancellationToken ct = default);

    /// <summary>Undoes a standing admit and puts the guest back to ticketed; any other scan stays as it is.</summary>
    Task UndoAsync(Guid scanId, Guid eventSettingsId, Guid actorUserId, CancellationToken ct = default);
}

internal sealed class GateDemoWrites(
    IGateRepository repository, ITicketWrite tickets, IAuditLogService audit, IClock clock) : IGateDemoWrites
{
    private const string UndoReason = "Demo world reset";

    public async Task<IReadOnlySet<Guid>> GetScanIdsAsync(CancellationToken ct = default) =>
        (await repository.GetScansSinceAsync(Instant.MinValue, ct)).Select(s => s.Id).ToHashSet();

    public async Task RecordAsync(GateScanEvent scan, Guid eventSettingsId, CancellationToken ct = default)
    {
        var stored = (await repository.GetScansSinceAsync(Instant.MinValue, ct)).FirstOrDefault(s => s.Id == scan.Id);
        if (stored is null)
            await repository.RecordScanAsync(scan, ct);
        if ((stored ?? scan) is { IsLiveAdmit: true, GuestUserId: { } guest, OccurredAt: var arrivedAt })
            await tickets.RecordParticipationAsync(guest, eventSettingsId, ParticipationStatus.Attended, arrivedAt, ct);
    }

    public async Task UndoAsync(Guid scanId, Guid eventSettingsId, Guid actorUserId, CancellationToken ct = default)
    {
        if (await repository.UndoAdmitAsync(scanId, clock.GetCurrentInstant(), actorUserId, UndoReason, ct) is not { } undone)
            return;
        await audit.LogAsync(GateAuditActions.GateAdmitUndone, nameof(GateScanEvent), undone.Id,
            $"Undid a gate admit ({undone.Verdict}): {UndoReason}", actorUserId,
            targetId: undone.GuestUserId, targetType: undone.GuestUserId is null ? null : AuditSubjectTypes.User);
        if (undone.GuestUserId is { } guest)
            await tickets.UndoCheckInAsync(guest, eventSettingsId, ct);
    }
}
