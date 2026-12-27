using AwesomeAssertions;
using Humans.Camps.Data;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The camps.event-ids handover against the real tables.</summary>
public class CampsEventIdsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    [HumansFact(Timeout = 180000)]
    public async Task Startup_YearsStillThere_GivesSeasonsTheirEvent()
    {
        await RevertDropAsync<CampsDbContext>("camps.event-ids");
        var camp = Guid.NewGuid();
        var season = Guid.NewGuid();
        var stamped = Guid.NewGuid();
        await ExecuteAsync($"""
            INSERT INTO camps ("Id", "Slug", "ContactEmail", "ContactPhone", "HideHistoricalNames", "IsSwissCamp",
                "TimesAtNowhere", "CreatedByUserId", "CreatedAt", "UpdatedAt") VALUES
                ('{camp}', 'handover-{camp:N}', 'a@b.test', '1', false, false, 0, '{Guid.NewGuid()}', now(), now());
            INSERT INTO camp_seasons ("Id", "CampId", "Year", "EventSettingsId", "Name", "Status", "BlurbLong", "BlurbShort",
                "Languages", "AcceptingMembers", "KidsWelcome", "KidsVisiting", "HasPerformanceSpace", "Vibes",
                "AdultPlayspace", "MemberCount", "EeSlotCount", "CreatedAt", "UpdatedAt") VALUES
                ('{season}', '{camp}', {NoEventYear}, NULL, 'Camp', 'Active', '', '', 'en', 'Yes', 'Yes', 'Yes', 'No', '[]', 'No', 1, 0, now(), now()),
                ('{stamped}', '{camp}', {Year}, '{Later}', 'Camp', 'Active', '', '', 'en', 'Yes', 'Yes', 'Yes', 'No', '[]', 'No', 1, 0, now(), now());
            """);

        await RestartAsync();

        (await EventIdAsync("camp_seasons", "Id", season)).Should().Be(Earliest.ToString());
        (await EventIdAsync("camp_seasons", "Id", stamped)).Should().Be(Later.ToString());
        (await AuditAsync("CampSeasonEventStamped", season)).Should().Be($"Filed {NoEventYear} under Burn {Year} A");
        (await LeftoversAsync("camp_seasons")).Should().BeNull();
    }
}
