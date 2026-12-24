using AwesomeAssertions;
using Humans.Settings.Contracts;
using Humans.Tickets.Domain;
using Humans.Tickets.Services;
using NodaTime;

namespace Humans.Tickets.Tests.Services;

public class VendorEventMatchTests
{
    private static readonly EventSettingsInfo Withdrawn = Event(new LocalDate(2026, 5, 1), EventSettingsStatus.Deleted);
    private static readonly EventSettingsInfo Event2026 = Event(new LocalDate(2026, 7, 7), EventSettingsStatus.Active);
    private static readonly EventSettingsInfo Event2027 = Event(new LocalDate(2027, 7, 6), EventSettingsStatus.Inactive);
    private static readonly EventSettingsInfo[] Events = [Event2027, Event2026, Withdrawn];

    [HumansFact]
    public void MatchVendorEvents_LateOrder_StaysWithItsEvent() =>
        TicketQueryService.MatchVendorEvents(
            [Order("ev_2026", 2026, 9, 1), Order("ev_2026", 2025, 12, 10)], Events)["ev_2026"].Should().Be(Event2026.Id);

    [HumansFact]
    public void MatchVendorEvents_SalesStartAfterEveryEvent_MatchesNone() =>
        TicketQueryService.MatchVendorEvents([Order("ev_2028", 2027, 12, 1)], Events)["ev_2028"].Should().BeNull();

    private static TicketOrder Order(string vendorEventId, int year, int month, int day) => new()
    {
        VendorEventId = vendorEventId,
        PurchasedAt = Instant.FromUtc(year, month, day, 12, 0),
    };

    private static EventSettingsInfo Event(LocalDate gate, EventSettingsStatus status) => new(
        Guid.NewGuid(), "Event", gate.Year, "Europe/Madrid", gate, -14, 6, 9, new Dictionary<int, int>(), null, null, status);
}
