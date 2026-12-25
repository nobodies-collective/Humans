using AwesomeAssertions;
using Humans.Grants.Data;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The grants.event-ids handover against the real tables.</summary>
public class GrantsEventIdsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Startup_YearsStillThere_GivesProgramsTheirEvent()
    {
        await RevertDropAsync<GrantsDbContext>("grants.event-ids");
        var program = Guid.NewGuid();
        var stamped = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO grant_programs ("Id", "Name", "Entitles", "Year", "EventSettingsId", "IssuedBy", "Status",
                "CreatedByUserId", "CreatedAt", "UpdatedAt") VALUES
                ('{program}', 'Build crew', 'A ticket', {NoEventYear}, NULL, 'Managers', 'Open', '{Guid.NewGuid()}', now(), now()),
                ('{stamped}', 'Low income', 'A ticket', {Year}, '{Later}', 'Managers', 'Open', '{Guid.NewGuid()}', now(), now());
            """);

        await RestartAsync();

        (await EventIdAsync("grant_programs", "Id", program)).Should().Be(Earliest.ToString());
        (await EventIdAsync("grant_programs", "Id", stamped)).Should().Be(Later.ToString());
        (await AuditAsync("GrantProgramEventStamped", program)).Should().Be($"Filed {NoEventYear} under Burn {Year} A");
        (await LeftoversAsync("grant_programs")).Should().BeNull();
    }
}
