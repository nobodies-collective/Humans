using AwesomeAssertions;
using Humans.Containers.Data;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The containers.event-ids handover against the real tables.</summary>
public class ContainersEventIdsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Startup_YearsStillThere_GivesPlacementsTheirEvent()
    {
        await RevertDropAsync<ContainersDbContext>("containers.event-ids");
        var ofYear = Guid.NewGuid();
        var noEvent = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO containers ("Id", "Name", "CreatedAt", "UpdatedAt") VALUES
                ('{ofYear}', 'Of year', now(), now()), ('{noEvent}', 'No event', now(), now());
            INSERT INTO container_placements ("ContainerId", "Year", "EventSettingsId", "CreatedAt", "UpdatedAt") VALUES
                ('{ofYear}', {Year}, NULL, now(), now()),
                ('{noEvent}', {NoEventYear}, NULL, now(), now());
            """);

        await RestartAsync();

        (await EventIdAsync("container_placements", "ContainerId", ofYear)).Should().Be(Earliest.ToString());
        (await EventIdAsync("container_placements", "ContainerId", noEvent)).Should().Be(Earliest.ToString());
        (await AuditAsync("ContainerPlacementEventStamped", noEvent))
            .Should().Be($"Placement of {NoEventYear} given the event Burn {Year} A");
        (await LeftoversAsync("container_placements")).Should().BeNull();
    }
}
