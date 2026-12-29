using System.Net;
using AwesomeAssertions;
using Humans.Budget.Contracts;
using Humans.Budget.Data;
using Humans.Budget.Domain;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Integration.Tests.Controllers;

/// <summary>A mis-bound resource key still answers 200, showing the key's name.</summary>
public class BudgetPageRenderTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private static readonly string[] Pages =
    [
        "/Budget",
        "/Budget/Summary",
        "/Budget/Admin",
        "/Budget/Admin/Years",
        "/Finance/CashFlow",
        "/Budget/Admin/Changes",
    ];

    /// <summary>Without an active year most pages show only a notice.</summary>
    private async Task SeedActiveBudgetYearAsync()
    {
        var now = SystemClock.Instance.GetCurrentInstant();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BudgetDbContext>();

        var yearId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();

        db.BudgetYears.Add(new BudgetYear
        {
            Id = yearId,
            Year = "2026",
            Name = "Budget 2026",
            Status = BudgetYearStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.BudgetGroups.Add(new BudgetGroup
        {
            Id = groupId,
            BudgetYearId = yearId,
            Name = "Departments",
            IsDepartmentGroup = true,
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.BudgetCategories.Add(new BudgetCategory
        {
            Id = categoryId,
            BudgetGroupId = groupId,
            Name = "Cantina",
            AllocatedAmount = -1000m,
            ExpenditureType = ExpenditureType.OpEx,
            CreatedAt = now,
            UpdatedAt = now,
        });
        db.BudgetLineItems.Add(new BudgetLineItem
        {
            Id = Guid.NewGuid(),
            BudgetCategoryId = categoryId,
            Description = "Food",
            Amount = -250m,
            ExpectedDate = new LocalDate(2026, 6, 1),
            CreatedAt = now,
            UpdatedAt = now,
        });

        await db.SaveChangesAsync(CancellationToken.None);
    }

    [HumansFact(Timeout = 120000)]
    public async Task BudgetPages_Render_NoRawKeys()
    {
        await SeedActiveBudgetYearAsync();
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        foreach (var url in Pages)
        {
            var response = await Client.GetAsync(url);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"GET {url} must render");

            var html = await response.Content.ReadAsStringAsync();

            html.Should().NotContain("Budget_", $"GET {url} rendered a raw resource key");
        }
    }

    [HumansFact(Timeout = 120000)]
    public async Task BudgetSummary_Renders_OwnCopy()
    {
        await SeedActiveBudgetYearAsync();
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        var html = await (await Client.GetAsync("/Budget/Summary")).Content.ReadAsStringAsync();

        html.Should().Contain("Total Income",
            because: "Budget_TotalIncome resolves through IStringLocalizer<BudgetResource>");
    }

    [HumansFact(Timeout = 120000)]
    public async Task BudgetPages_Spanish_UseSatelliteAssemblies()
    {
        // The neutral set is embedded in the main assembly and fallback is silent, so only Spanish proves the
        // satellites. HtmlEncoder escapes non-ASCII, so the checks stay on ASCII runs.
        await SeedActiveBudgetYearAsync();
        await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);

        // Accept-Language doesn't reach a signed-in user: the PreferredLanguage provider short-circuits the chain. Switch
        // the way the UI does.
        var switcherPage = await (await Client.GetAsync("/Budget/Summary")).Content.ReadAsStringAsync();
        var token = ExtractAntiForgeryToken(switcherPage);
        token.Should().NotBeNullOrEmpty();
        await Client.PostAsync("/Language/SetLanguage", new FormUrlEncodedContent(
            [
                new KeyValuePair<string, string>("__RequestVerificationToken", token),
                new KeyValuePair<string, string>("culture", "es"),
            ]));

        var response = await Client.GetAsync("/Budget/Summary");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var html = await response.Content.ReadAsStringAsync();

        html.Should().Contain("Presupuesto");        // Budget_TitleYear
        html.Should().Contain("Ingresos totales");   // Budget_TotalIncome
        html.Should().NotContain("Total Income");
        html.Should().NotContain("Budget_");
    }

    private static string? ExtractAntiForgeryToken(string html)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]{0,200}value=\"(?<token>[^\"]+)\"",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
                | System.Text.RegularExpressions.RegexOptions.ExplicitCapture,
            TimeSpan.FromSeconds(2));
        return match.Success ? match.Groups["token"].Value : null;
    }
}
