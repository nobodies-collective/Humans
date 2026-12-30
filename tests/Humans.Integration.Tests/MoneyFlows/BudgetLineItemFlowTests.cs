using AwesomeAssertions;
using Humans.Budget.Contracts;
using Humans.Integration.Tests.Infrastructure;
using Humans.Teams.Contracts;
using Humans.Teams.Services;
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
        var ownCategory = await DepartmentCategoryAsync(own);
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
    private async Task<(TestMember Coordinator, TeamInfo Department)> CoordinatorAsync()
    {
        var http = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
        });
        var id = await Factory.SignInAsFullyOnboardedAsync(http, DevPersona.Coordinator);
        var department = await App.AsSystemAsync(async sp =>
        {
            var teams = sp.GetRequiredService<ITeamService>();
            var own = await teams.GetEffectiveBudgetCoordinatorTeamIdsAsync(id);
            return (await teams.GetTeamsAsync()).Values.Single(t => own.Contains(t.Id) && t.ParentTeamId is null);
        });
        return (new TestMember(id, string.Empty, string.Empty, http), department);
    }

    /// <summary>As finance does it: a team with a budget gets its category from Sync Departments.</summary>
    private async Task<Guid> DepartmentCategoryAsync(TeamInfo department)
    {
        var updated = await App.AsSystemAsync(sp => sp.GetRequiredService<ITeamManagementService>().UpdateTeamAsync(
            department.Id, department.Name, department.Description, department.RequiresApproval, reactivate: false, hasBudget: true));
        updated.ErrorMessage.Should().BeNull();
        await PostOkAsync(Treasurer, $"/Budget/Admin/Years/{BudgetYearId}/SyncDepartments");
        return (await YearAsync()).Groups.SelectMany(g => g.Categories).Single(c => c.TeamId == department.Id).Id;
    }

    private static Task<HttpResponseMessage> SaveAsync(TestMember member, string url, Guid category, string description, decimal amount) =>
        PostOkAsync(member, url, ("budgetCategoryId", category.ToString()), ("description", description), ("amount", Money(amount)), ("vatRate", "21"));

    private async Task<IReadOnlyList<BudgetLineItemDetail>> LinesAsync(Guid category) =>
        (await YearAsync()).Groups.SelectMany(g => g.Categories).Single(c => c.Id == category).LineItems;
}
