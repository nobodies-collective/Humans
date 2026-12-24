using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;

namespace Humans.Integration.Tests.Services;

/// <summary>The budget.year-event handover against the real tables.</summary>
public class BudgetYearEventHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    private const string Key = "budget.year-event";

    [HumansFact(Timeout = 180000)]
    public async Task Apply_UnlinkedYears_GetTheirEvent()
    {
        await SeedEventsAsync();
        var plain = await AddYearAsync($"{Year}", null);
        var labelled = await AddYearAsync($"DEMO-{Year}", "ev_7718745");
        var typed = await AddYearAsync($"{Year}-B", Later.ToString());
        var noEvent = await AddYearAsync($"{NoEventYear}", null);
        var noYear = await AddYearAsync("Reserve", null);

        (await ApplyAsync(Key)).Should().BeGreaterThanOrEqualTo(3);

        (await EventIdAsync("budget_years", "Id", plain)).Should().Be(Earliest.ToString());
        (await EventIdAsync("budget_years", "Id", labelled)).Should().Be(Earliest.ToString());
        (await EventIdAsync("budget_years", "Id", typed)).Should().Be(Later.ToString());
        (await EventIdAsync("budget_years", "Id", noEvent)).Should().BeNull();
        (await EventIdAsync("budget_years", "Id", noYear)).Should().BeNull();
        (await ScalarAsync($"""SELECT "Description" FROM audit_log_temporary_entries WHERE "Action" = 'BudgetChanged' AND "SubjectId" = '{plain}'"""))
            .Should().Be($"Linked budget year 'Budget {Year}' to Burn {Year} A");
        (await ApplyAsync(Key)).Should().Be(0);
    }

    private async Task<Guid> AddYearAsync(string label, string? platformEventId)
    {
        var id = Guid.NewGuid();
        var typed = platformEventId is null ? "NULL" : $"'{platformEventId}'";
        await ExecuteAsync($"""
            INSERT INTO budget_years ("Id", "Year", "Name", "PlatformEventId", "Status", "IsArchived", "CreatedAt", "UpdatedAt")
            VALUES ('{id}', '{label}', 'Budget {label}', {typed}, 'Draft', false, now(), now());
            """);
        return id;
    }
}
