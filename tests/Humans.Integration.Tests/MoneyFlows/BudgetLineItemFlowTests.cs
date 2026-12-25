using AwesomeAssertions;
using Humans.Budget.Contracts;
using Humans.Integration.Tests.Infrastructure;
using Humans.Teams.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Humans.Integration.Tests.MoneyFlows;

/// <summary>A department coordinator planning their own budget, with the role that lets them do it.</summary>
public sealed class BudgetLineItemFlowTests(HumansTestDatabase database) : MoneyFlowTestBase(database)
{
    [HumansFact]
    public async Task LineItems_OtherDepartment_CoordinatorCannotChange()
    {
        await OpenBooksAsync();
        var (coordinator, own) = await CoordinatorAsync();
        var ownCategory = await CategoryAsync("Shade", own);
        await SaveAsync(coordinator, "/Budget/LineItems/Create", ownCategory, "Poles", 100m);
        await SaveAsync(Treasurer, "/Budget/LineItems/Create", CategoryId, "Hammers", 200m);
        var theirs = (await LinesAsync(CategoryId)).Single();

        await SaveAsync(coordinator, "/Budget/LineItems/Create", CategoryId, "Nails", 1m);
        await SaveAsync(coordinator, $"/Budget/LineItems/{theirs.Id}/Update", CategoryId, "Hammers", 1m);
        // The page's own category in the form does not make the line theirs.
        await SaveAsync(coordinator, $"/Budget/LineItems/{theirs.Id}/Update", ownCategory, "Hammers", 1m);
        await PostOkAsync(coordinator, $"/Budget/LineItems/{theirs.Id}/Delete");

        (await LinesAsync(CategoryId)).Should().Equal(theirs);
        (await LinesAsync(ownCategory)).Should().ContainSingle(l => l.Description == "Poles" && l.Amount == 100m);
    }

    /// <summary>The coordinator persona and the department it was seeded with.</summary>
    private async Task<(TestMember Coordinator, Guid TeamId)> CoordinatorAsync()
    {
        var http = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var id = await Factory.SignInAsFullyOnboardedAsync(http, DevPersona.Coordinator);
        var teams = await App.AsSystemAsync(sp => sp.GetRequiredService<ITeamService>().GetEffectiveBudgetCoordinatorTeamIdsAsync(id));
        return (new TestMember(id, string.Empty, string.Empty, http), teams.First());
    }

    private async Task<Guid> CategoryAsync(string name, Guid teamId)
    {
        var group = (await YearAsync()).Groups.Single(g => g.Name is "Site");
        await PostOkAsync(Treasurer, "/Budget/Admin/Categories/Create",
            ("budgetGroupId", group.Id.ToString()), ("name", name), ("allocatedAmount", "1000"), ("teamId", teamId.ToString()),
            ("expenditureType", nameof(ExpenditureType.OpEx)), ("budgetYearId", BudgetYearId.ToString()));
        return (await YearAsync()).Groups.Single(g => g.Id == group.Id).Categories.Single(c => string.Equals(c.Name, name, StringComparison.Ordinal)).Id;
    }

    private static Task<HttpResponseMessage> SaveAsync(TestMember member, string url, Guid category, string description, decimal amount) =>
        PostOkAsync(member, url, ("budgetCategoryId", category.ToString()), ("description", description), ("amount", Money(amount)), ("vatRate", "21"));

    private async Task<IReadOnlyList<BudgetLineItemDetail>> LinesAsync(Guid category) =>
        (await YearAsync()).Groups.SelectMany(g => g.Categories).Single(c => c.Id == category).LineItems;
}
