using Humans.Budget.Contracts;
using Humans.Budget.Services;
using Humans.DemoData.People;
using Humans.DemoData.Teams;
using Humans.DemoData.Telling;
using Humans.DemoData.Tickets;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Budget;

/// <summary>
/// A budget for every event: the first one is archived, last year's is closed, this year's is what everybody plans in,
/// and next year's is a draft. Ticket income comes in from the ticket sale through the app's own nightly job.
/// </summary>
internal static class BudgetScenes
{
    // The two ticket categories the app gives every budget.
    private const string Sales = "Ticket Revenue";
    private const string Fees = "Processing Fees";

    /// <summary>Coordinators take this long to fill in their part.</summary>
    private const int Filling = 9;

    public static readonly IReadOnlyList<Scene> All =
    [
        .. Told(BudgetPlans.First, "The first budget"),
        new(-700, "The first budget is closed", world => MoveAsync(world, BudgetPlans.First, BudgetYearStatus.Closed)),
        new(-640, "The first budget is archived", world => AsTreasurerAsync(world, async budget =>
            Accepted((await budget.ArchiveYearAsync(IdOf(world, BudgetPlans.First))).Refusal, "archive the first budget"))),

        .. Told(BudgetPlans.LastYear, "Last year's budget"),
        new(-330, "Last year's budget is closed", world => MoveAsync(world, BudgetPlans.LastYear, BudgetYearStatus.Closed)),

        .. Told(BudgetPlans.ThisYear, "This year's budget"),
        new(-150, "The treasurer guesses how tickets will sell", GuessSalesAsync),
        .. Enumerable.Range(0, 1 + (-71 - TicketPlans.Opened) / 7).Select(week => new Scene(TicketPlans.Opened + 3 + week * 7,
            "Ticket income lands in the budget", world => world.RunJobAsync("budget-ticketing-sync")) { Time = new LocalTime(5, 35) }),
        new(-70, "Ticket income lands in the budget", world => world.RunJobAsync("budget-ticketing-sync")) { Time = new LocalTime(5, 35) },

        new(BudgetPlans.NextYear.Day, "Next year's budget is drafted", world => MakeAsync(world, BudgetPlans.NextYear)),
        new(BudgetPlans.NextYear.Day + 1, "Next year's budget is drafted", world => FillAsync(world, BudgetPlans.NextYear)),
    ];

    /// <summary>The treasurer divides the money, coordinators say what they need it for, and then everybody can see it.</summary>
    private static IEnumerable<Scene> Told(BudgetPlan plan, string name) =>
    [
        new(plan.Day, $"{name} is made", world => MakeAsync(world, plan)),
        new(plan.Day + Filling, $"{name} is filled in", world => FillAsync(world, plan)),
        new(plan.Day + Filling + 5, $"{name} is approved", world => MoveAsync(world, plan, BudgetYearStatus.Active)),
    ];

    private static Task MakeAsync(World world, BudgetPlan plan) => AsTreasurerAsync(world, async budget =>
    {
        var made = await budget.CreateYearAsync(world.Cast.Id(plan.Event));
        Accepted(made.Refusal, $"make a budget for {plan.Event}");
        world.Cast.Add(KeyOf(plan), made.Value!.Id);

        var year = await ReadAsync(budget, world, plan);
        foreach (var department in plan.Departments)
            await AllocateAsync(budget, CategoryOf(year, world, department), department.Amount, department.Type);
        if (plan.TicketSales != 0)
        {
            await AllocateAsync(budget, TicketCategory(year, Sales), plan.TicketSales, ExpenditureType.OpEx);
            await AllocateAsync(budget, TicketCategory(year, Fees), plan.TicketFees, ExpenditureType.OpEx);
            await AddLinesAsync(budget, world.Gate, plan, TicketCategory(year, Sales).Id, plan.SoldByHand);
        }

        foreach (var group in plan.Groups)
        {
            var added = await budget.CreateGroupAsync(year.Id, group.Name, group.IsRestricted);
            Accepted(added.Refusal, $"add {group.Name}");
            foreach (var category in group.Categories)
            {
                var allocated = await budget.CreateCategoryAsync(added.Value!.Id, category.Name, category.Amount, category.Type, teamId: null);
                Accepted(allocated.Refusal, $"add {category.Name}");
                await AddLinesAsync(budget, world.Gate, plan, allocated.Value!.Id, category.Lines);
            }
        }
    });

    /// <summary>The treasurer does it for a team that has no coordinator yet.</summary>
    private static async Task FillAsync(World world, BudgetPlan plan)
    {
        foreach (var department in plan.Departments.Where(d => d.Lines.Length > 0))
        {
            var team = TeamPlans.Of(department.Name);
            await world.AsAsync(world.Cast[TeamScenes.LeadDay(team) < plan.Day + Filling ? team.Leads[0] : NamedPeople.Treasurer], async services =>
            {
                var budget = services.GetRequiredService<IBudgetManagement>();
                var year = await ReadAsync(budget, world, plan);
                await AddLinesAsync(budget, world.Gate, plan, CategoryOf(year, world, department).Id, department.Lines);
            });
        }
    }

    private static Task MoveAsync(World world, BudgetPlan plan, BudgetYearStatus status) => AsTreasurerAsync(world, async budget =>
        Accepted((await budget.UpdateYearStatusAsync(IdOf(world, plan), status)).Refusal, $"make {KeyOf(plan)} {status}"));

    private static Task GuessSalesAsync(World world) => AsTreasurerAsync(world, async budget =>
    {
        var year = await ReadAsync(budget, world, BudgetPlans.ThisYear);
        var start = world.Gate.PlusDays(TicketPlans.Opened);
        var guessed = await budget.UpdateTicketingProjectionAsync(year.Groups.Single(g => g.IsTicketingGroup).Id, start, world.Gate,
            initialSalesCount: 60, dailySalesRate: 2.6m, averageTicketPrice: 145m, vatRate: 10,
            stripeFeePercent: 1.5m, stripeFeeFixed: 0.25m, platformFeePercent: 0m, refreshProjections: true);
        Accepted(guessed.Refusal, "guess the ticket sales");
    });

    private static Task AsTreasurerAsync(World world, Func<IBudgetManagement, Task> act) =>
        world.AsAsync(world.Cast[NamedPeople.Treasurer], services => act(services.GetRequiredService<IBudgetManagement>()));

    private static async Task AllocateAsync(IBudgetManagement budget, BudgetCategoryDetail category, decimal amount, ExpenditureType type) =>
        Accepted((await budget.UpdateCategoryAsync(category.Id, category.Name, amount, type)).Refusal, $"set the amount of {category.Name}");

    private static async Task AddLinesAsync(IBudgetManagement budget, LocalDate gate, BudgetPlan plan, Guid category, LinePlan[] lines)
    {
        foreach (var line in lines)
        {
            LocalDate? expected = line.DaysBefore is { } days ? gate.PlusYears(plan.Years).PlusDays(-days) : null;
            var added = await budget.CreateLineItemAsync(category, line.What, line.Amount, responsibleTeamId: null, line.Notes, expected, line.Vat);
            Accepted(added.Refusal, $"plan {line.What}");
        }
    }

    private static async Task<BudgetYearDetail> ReadAsync(IBudgetManagement budget, World world, BudgetPlan plan) =>
        (await budget.GetYearByIdAsync(IdOf(world, plan)))!;

    private static BudgetCategoryDetail CategoryOf(BudgetYearDetail year, World world, CategoryPlan department) =>
        year.Groups.Single(g => g.IsDepartmentGroup).Categories.Single(c => c.TeamId == world.Cast.Id(department.Name));

    private static BudgetCategoryDetail TicketCategory(BudgetYearDetail year, string name) =>
        year.Groups.Single(g => g.IsTicketingGroup).Categories.Single(c => string.Equals(c.Name, name, StringComparison.Ordinal));

    private static string KeyOf(BudgetPlan plan) => $"budget:{plan.Event}";

    private static Guid IdOf(World world, BudgetPlan plan) => world.Cast.Id(KeyOf(plan));

    private static void Accepted(string? refusal, string what) => World.Require(refusal is null, $"The app would not {what}: {refusal}");
}
