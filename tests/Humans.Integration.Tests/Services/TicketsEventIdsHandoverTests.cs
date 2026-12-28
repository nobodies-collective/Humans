using AwesomeAssertions;
using Humans.Tickets.Data;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The tickets.event-ids handover against the real tables.</summary>
public class TicketsEventIdsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Startup_YearsStillThere_GivesParticipationsTheirEvent()
    {
        await RevertDropAsync<TicketsDbContext>("tickets.event-ids");
        var user = Guid.NewGuid();
        var record = Guid.NewGuid();
        var cleared = Guid.NewGuid();
        var deletedOnly = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO ticket_event_participations ("Id", "UserId", "Year", "EventSettingsId", "Status", "Source") VALUES
                ('{record}', '{user}', {Year}, NULL, 'Attended', 'TicketSync'),
                ('{cleared}', '{Guid.NewGuid()}', {Year}, NULL, NULL, 'UserDeclared'),
                ('{deletedOnly}', '{Guid.NewGuid()}', {DeletedOnlyYear}, NULL, 'Attended', 'AdminBackfill');
            """);

        await RestartAsync();

        foreach (var id in new[] { record, cleared, deletedOnly })
            (await EventIdAsync("ticket_event_participations", "Id", id)).Should().Be(Earliest.ToString());
        (await AuditAsync("ParticipationEventStamped", user)).Should().Be($"Participation of {Year} given the event Burn {Year} A");
        (await LeftoversAsync("ticket_event_participations")).Should().BeNull();
    }
}
