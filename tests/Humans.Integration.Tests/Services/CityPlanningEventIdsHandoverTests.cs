using AwesomeAssertions;
using Humans.CityPlanning.Data;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The city-planning.event-ids handover against the real tables.</summary>
public class CityPlanningEventIdsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Startup_YearsStillThere_GivesSettingsTheirEvent()
    {
        await RevertDropAsync<CityPlanningDbContext>("city-planning.event-ids");
        var row = Guid.NewGuid();
        var stamped = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO city_settings ("Id", "Year", "EventSettingsId", "IsContainerPlacementOpen", "UpdatedAt") VALUES
                ('{row}', {DeletedOnlyYear}, NULL, false, now()),
                ('{stamped}', {Year}, '{Later}', false, now());
            """);

        await RestartAsync();

        (await EventIdAsync("city_settings", "Id", row)).Should().Be(Earliest.ToString());
        (await EventIdAsync("city_settings", "Id", stamped)).Should().Be(Later.ToString());
        (await AuditAsync("CityPlanningSettingsEventStamped", row))
            .Should().Be($"Settings row of {DeletedOnlyYear} given the event Burn {Year} A");
        (await LeftoversAsync("city_settings")).Should().BeNull();
    }
}
