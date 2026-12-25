using Humans.Base.Constants;
using Humans.Base.Demo;
using Humans.Gate.Domain;
using Humans.Settings.Contracts;
using Humans.Tickets.Contracts;
using NodaTime;

namespace Humans.Gate.Services.Demo;

/// <summary>
/// Four days at the gate for the active event, on the tickets Tickets' story sold: early, normal and supervised
/// arrivals, a family, every kind of refusal, a scan nobody decided and one that was undone.
/// </summary>
/// <remarks>Never sets the general entry time: that is the host's, and the report says so while it is missing.</remarks>
internal sealed class GateDemoStory(
    ISettingsService settings, ITicketGateLookup tickets, IGateService gate, IGateDemoWrites writes, IClock clock) : IDemoStory
{
    private const string ScanKeyPrefix = "gate:scan:";

    public DemoStoryKey Key => new("gate");

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey, new("tickets")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (settings.GetActiveEventSettings() is not { } evt)
        {
            world.Report("gate: no active event, so nobody was scanned. Create one in Settings, then top up.");
            return;
        }

        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        var issued = await tickets.GetIssuedTicketsForEventAsync(evt.Id, ct);
        var scans = (await writes.GetScansAsync(ct)).Select(s => s.Id).ToHashSet();
        var now = clock.GetCurrentInstant();
        foreach (var spec in Specs)
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(spec.Holder), out var holderId)
                || FindTicket(issued, holderId, spec) is not { } ticket)
                continue;
            await world.EnsureAsync($"{ScanKeyPrefix}{evt.Id:N}:{spec.Slug}",
                (id, _) => Task.FromResult(scans.Contains(id)),
                async (planned, token) =>
                {
                    if (!scans.Contains(planned))
                        await writes.RecordAsync(Build(planned, spec, ticket, now, world.ActorUserId), evt.Id, token);
                    return planned;
                }, ct);
        }

        if ((await world.MadeAsync(ScanKeyPrefix, ct)).Count == 0)
            world.Report($"gate: the demo sold no tickets for {evt.EventName}, so nobody was scanned.");
        if (!(await gate.GetSettingsAsync(ct)).IsCutoffConfigured)
            world.Report("gate: no general entry time is set, so the terminal shows amber for every valid ticket. Set one in Settings, under Gate.");
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var scans = (await writes.GetScansAsync(ct)).ToDictionary(s => s.Id);
        foreach (var (key, id) in await world.MadeAsync(ScanKeyPrefix, ct))
        {
            if (scans.GetValueOrDefault(id) is { IsLiveAdmit: true } admit)
                await writes.UndoAsync(admit, Guid.ParseExact(key.AsSpan(ScanKeyPrefix.Length, 32), "N"), world.ActorUserId, ct);
            await world.MarkRetiredAsync(key, ct);
        }
    }

    /// <summary>The person's own ticket, or that of a child who comes in with them.</summary>
    private static IssuedTicketInfo? FindTicket(IReadOnlyList<IssuedTicketInfo> issued, Guid holderId, Spec spec) => issued
        .Where(t => spec.Child is null
            ? t.HolderUserId == holderId
            : t.HolderUserId is null && t.EntryUserId == holderId && t.HolderName.StartsWith(spec.Child, StringComparison.Ordinal))
        .Where(t => t.IsValid != (spec.Verdict == GateVerdict.RejectedInvalid))
        .OrderBy(t => t.Id)
        .FirstOrDefault();

    private static GateScanEvent Build(Guid id, Spec spec, IssuedTicketInfo ticket, Instant now, Guid actorUserId)
    {
        var at = now - Duration.FromDays(spec.DaysAgo);
        var barcode = GateBarcode.Normalize(ticket.Barcode);
        var admit = spec.Verdict is GateVerdict.Admitted or GateVerdict.AdmittedEarly
            or GateVerdict.AdmittedEarlyOverride or GateVerdict.AdmittedChildWithAdult;
        var supervised = spec.Verdict is GateVerdict.AdmittedEarlyOverride or GateVerdict.AdmittedChildWithAdult;
        return new GateScanEvent
        {
            Id = id,
            OccurredAt = at,
            ClientScanAt = at,
            ScannedByUserId = SystemUserIds.GateTerminal,
            Barcode = barcode,
            CheckoutTicketId = ticket.Id,
            GuestUserId = ticket.HolderUserId,
            Verdict = spec.Verdict,
            LaneId = "lane-1",
            OverrideByUserId = supervised ? SystemUserIds.GateTerminal : null,
            AdmitDedupeKey = admit && spec.UndoReason is null ? barcode : null,
            UndoneAt = spec.UndoReason is null ? null : at + Duration.FromMinutes(6),
            UndoneByUserId = spec.UndoReason is null ? null : actorUserId,
            UndoReason = spec.UndoReason,
        };
    }

    /// <summary><paramref name="Holder"/> is the cast number Tickets' story sold the ticket to.</summary>
    private sealed record Spec(string Slug, int Holder, double DaysAgo, GateVerdict Verdict, string? Child = null, string? UndoReason = null);

    private static readonly IReadOnlyList<Spec> Specs =
    [
        new("early", 1, 3.4, GateVerdict.AdmittedEarly),
        new("early-vip", 5, 3.3, GateVerdict.AdmittedEarly),
        new("too-early", 7, 3.2, GateVerdict.RejectedTooEarly),
        new("too-early-overruled", 7, 3.19, GateVerdict.AdmittedEarlyOverride),
        new("again", 1, 2.3, GateVerdict.RejectedDuplicate),
        new("crew", 11, 2.2, GateVerdict.AdmittedEarly),
        new("voided", 36, 2.1, GateVerdict.RejectedInvalid),
        new("parent", 2, 1.4, GateVerdict.Admitted),
        new("small-child", 2, 1.399, GateVerdict.AdmittedChildWithAdult, Child: "Nilo"),
        new("older-child", 2, 1.398, GateVerdict.Admitted, Child: "Vera"),
        new("other-name", 10, 1.3, GateVerdict.RejectedNameMismatch),
        new("other-name-settled", 10, 1.28, GateVerdict.Admitted),
        new("mistake", 40, 1.2, GateVerdict.Admitted, UndoReason: "Scanned the phone of the person behind them"),
        new("friend", 20, 0.12, GateVerdict.Admitted),
        new("friends-buyer", 3, 0.119, GateVerdict.Admitted),
        new("undecided", 33, 0.08, GateVerdict.Unresolved),
        new("guest", 15, 0.05, GateVerdict.Admitted),
    ];
}
