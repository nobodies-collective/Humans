using Humans.Base.Demo;
using Humans.Budget.Contracts;
using Humans.Budget.Data;
using Humans.Settings.Contracts;
using Humans.Teams.Contracts;
using NodaTime;

namespace Humans.Budget.Services.Demo;

/// <summary>
/// The active event's budget: six demo departments (one over its amount, one with nothing planned), a restricted group,
/// a group that earns money, an empty one and the ticket sales still expected. When Settings' story made events around
/// the active one, they get a closed, a draft and an archived year. A database with budget years of its own gets none.
/// </summary>
/// <remarks>
/// Weeks already sold come from Tickets through the nightly ticket sales sync, never from here: the sync would set a
/// week it doesn't know to zero.
/// </remarks>
internal sealed class BudgetDemoStory(
    BudgetSeeding seeding, ISettingsService settings, ITeamService teams, ITeamSeeding teamSeeding, IClock clock) : IDemoStory
{
    private const string StartedKey = "budget:started";
    private const string YearKeyPrefix = "budget:year:";
    private const string PlanKeyPrefix = "budget:plan:";

    // Settings' story keys the events it makes this way.
    private const string EventKeyPrefix = "settings:event:";

    private const string Income = "Community income";
    private const string Shared = "Shared services";
    private const string Tickets = "Ticket Revenue";
    private const string Fees = "Processing Fees";

    private static readonly DemoStoryKey StoryKey = new("budget");

    private static readonly IReadOnlyList<YearPlan> Years =
    [
        new("active", EventKey: null, BudgetYearStatus.Active,
        [
            new("teams:team:gate", -14500m,
            [
                new("Radio hire, ten sets", -2480m, 21, 20, "Includes chargers and spare batteries."),
                new("Wristbands", -1860.50m, 21, 45),
                new("Shade and benches for the queue", -5200m, 21, 15, "Last year people waited an hour in the sun."),
                new("Night lights", -1375m, 21, 10),
            ]),
            new("teams:team:infrastructure", -62000m,
            [
                new("Fence hire", -28400m, 21, 30, "Two kilometres, with gates for trucks."),
                new("Toilets", -24650m, 21, 12, "One more than last year. Over our amount, to discuss."),
                new("Containers and crane", -14900m, 21, 28),
            ]),
            new("teams:team:participant-wellness", -9000m, []),
            new("teams:team:ice-and-water", -12300m,
            [
                new("Ice, four tonnes", -4800m, 10, 1),
                new("Cold container", -5400m, 21, 14),
                new("Water tests", -2100m, 21, 25, "Before, during and after."),
            ]),
            new("teams:team:power", -38000m,
            [
                new("Battery bank", -21500m, 21, 50, "Ours to keep, so it counts as an investment."),
                new("Cables and boxes", -9870.40m, 21, 35),
                new("Generator hire", -6200m, 21, 8),
            ], ExpenditureType.CapEx),
            new("teams:team:production-logistics", -16000m,
            [
                new("Van hire", -7350m, 21, 21),
                new("Fuel", -4100m, 21, null),
                new("Tolls and parking", -380m, 0, 5),
            ]),
        ],
        [
            new(Shared, true,
            [
                new("Insurance and permits", -19500m,
                [
                    new("Event insurance", -12800m, 0, 60, "Public liability and hired equipment."),
                    new("Municipal permits", -3900m, 0, 75),
                    new("Safety plan", -2650m, 21, 55),
                ]),
                new("Reserve", -15000m, [new("Accessibility", -4500m, 21, 18, "Ramps, and a quiet place to charge a wheelchair.")]),
            ]),
            new(Income, false,
            [
                new("Barrio contributions", 24000m, [new("First round", 14400m, 21, 40), new("Second round", 8150m, 21, 15)]),
                new("Shirts and mugs", 6000m, [new("Sales at the event", 5200m, 21, 0)]),
            ]),
            new("Ideas for later", false, []),
        ], TicketRevenue: 200000m, TicketFees: -9000m),
        new("closed", "last-year", BudgetYearStatus.Closed,
        [
            new("teams:team:gate", -11000m, [new("Radio hire", -2300m, 21, 20), new("Wristbands", -1705m, 21, 45)]),
            new("teams:team:infrastructure", -54000m, [new("Fence hire", -26100m, 21, 30), new("Toilets", -19800m, 21, 12)]),
            new("teams:team:power", -21000m, [new("Generator hire", -17600m, 21, 8)]),
        ],
        [new(Shared, true, [new("Insurance and permits", -17200m, [new("Event insurance", -11900m, 0, 60)])])],
        TicketRevenue: 168000m, TicketFees: -7400m,
        SoldByHand: [new("Tickets sold", 171300m, 10, 30, "Total from the old ticket shop.")]),
        new("draft", "next-year", BudgetYearStatus.Draft,
        [
            new("teams:team:gate", -15000m, []),
            new("teams:team:infrastructure", -65000m, [new("Fence hire", -29000m, 21, 30, "Quote from this year, plus a little.")]),
        ],
        []),
        new("archived", "embers", BudgetYearStatus.Closed, [new("teams:team:power", -900m, [new("Extension leads", -240m, 21, 3)])], [], Archived: true),
    ];

    public DemoStoryKey Key => StoryKey;

    // Reads the events Settings' story makes. Add new("settings") once that story is on main.
    public IReadOnlyList<DemoStoryKey> After => [TeamsDemo.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        if (settings.GetActiveEventSettings() is not { } active)
        {
            world.Report("budget: no active event, so no budget year. Create one in Settings, then top up.");
            return;
        }

        // Asked once, before the first year is made: the ledger doesn't show a year that a cut-off run only half-made, so
        // a later look would take it for somebody else's.
        if ((await world.MadeAsync(StartedKey, ct)).Count == 0 && (await seeding.GetYearsAsync(ct)).Any(y => !y.IsArchived))
        {
            world.Report("budget: this database has budget years of its own, so the demo made none.");
            return;
        }
        await world.EnsureAsync(StartedKey, (_, _) => Task.FromResult(true), (id, _) => Task.FromResult(id), ct);

        var demoTeams = await world.MadeAsync(TeamsDemo.TeamKeyPrefix, ct);
        var events = await world.MadeAsync(EventKeyPrefix, ct);
        foreach (var plan in Years)
        {
            var yearEvent = plan.EventKey is null ? active
                : events.TryGetValue(EventKeyPrefix + plan.EventKey, out var eventId)
                    ? await settings.GetEventSettingsByIdAsync(eventId, ct)
                    : null;
            if (yearEvent is null) continue;

            var departments = await DepartmentsAsync(plan, demoTeams, world.ActorUserId, ct);
            var yearId = await world.EnsureAsync(
                YearKeyPrefix + plan.Slug,
                async (id, token) => (await seeding.GetYearsAsync(token)).Any(y => y.Id == id),
                async (id, token) =>
                {
                    await seeding.AddYearAsync(id, new BudgetYearEvent(yearEvent.Id, yearEvent.EventName),
                        [.. departments.Values.Select(t => new BudgetableTeamRef(t.Id, t.Name))], world.ActorUserId, token);
                    return id;
                },
                ct);
            // Told once: whatever people change in the plan afterwards is theirs.
            await world.EnsureAsync(
                PlanKeyPrefix + plan.Slug,
                (_, _) => Task.FromResult(true),
                async (_, token) =>
                {
                    await FillAsync(yearId, plan, yearEvent, departments, world.ActorUserId, token);
                    return yearId;
                },
                ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var years = (await seeding.GetYearsAsync(ct)).ToDictionary(y => y.Id);
        foreach (var (key, yearId) in await world.MadeAsync(YearKeyPrefix, ct))
        {
            if (years.TryGetValue(yearId, out var year) && !year.IsArchived)
            {
                if (year.Status == BudgetYearStatus.Active)
                    await seeding.SetStatusAsync(yearId, BudgetYearStatus.Closed, world.ActorUserId, ct);
                await seeding.ArchiveAsync(yearId, key[YearKeyPrefix.Length..], world.ActorUserId, ct);
            }
            await world.MarkRetiredAsync(key, ct);
        }
        foreach (var prefix in new[] { PlanKeyPrefix, StartedKey })
            foreach (var (key, _) in await world.MadeAsync(prefix, ct))
                await world.MarkRetiredAsync(key, ct);
    }

    /// <summary>The plan's demo teams by ledger key, each set to have a budget, which is what puts a team in one.</summary>
    private async Task<IReadOnlyDictionary<string, TeamInfo>> DepartmentsAsync(
        YearPlan plan, IReadOnlyDictionary<string, Guid> demoTeams, Guid actorUserId, CancellationToken ct)
    {
        var departments = new Dictionary<string, TeamInfo>(StringComparer.Ordinal);
        foreach (var key in plan.Departments.Select(d => d.Name).Where(demoTeams.ContainsKey))
        {
            if (await teams.GetTeamAsync(demoTeams[key], ct) is not { } team) continue;
            if (!team.HasBudget)
                await teamSeeding.UpdateTeamAsync(team.Id, team.Name, team.Description, team.RequiresApproval, team.IsActive,
                    team.ParentTeamId, team.GoogleGroupPrefix, team.CustomSlug, hasBudget: true,
                    cancellationToken: ct, actorUserId: actorUserId);
            departments[key] = team;
        }
        return departments;
    }

    /// <summary>Skips what a cut-off run already wrote. The status comes last, because a closed year takes no changes.</summary>
    private async Task FillAsync(
        Guid yearId, YearPlan plan, EventSettingsInfo yearEvent, IReadOnlyDictionary<string, TeamInfo> departments,
        Guid actorUserId, CancellationToken ct)
    {
        var year = await seeding.GetYearAsync(yearId, ct);
        if (year.Status == BudgetYearStatus.Closed) return;

        var departmentGroup = year.Groups.Single(g => g.IsDepartmentGroup);
        foreach (var category in plan.Departments.Where(d => departments.ContainsKey(d.Name)))
            await PlanAsync(departmentGroup, category with { Name = departments[category.Name].Name });
        foreach (var (name, isRestricted, categories) in plan.Groups)
        {
            var group = await seeding.EnsureGroupAsync(year, name, isRestricted, actorUserId, ct);
            foreach (var category in categories) await PlanAsync(group, category);
        }

        var ticketing = year.Groups.Single(g => g.IsTicketingGroup);
        await PlanAsync(ticketing, new CategoryPlan(Tickets, plan.TicketRevenue, plan.SoldByHand ?? []));
        await PlanAsync(ticketing, new CategoryPlan(Fees, plan.TicketFees, []));
        if (plan.Status == BudgetYearStatus.Active)
            await seeding.ProjectSalesAsync(Projection(ticketing.Id, yearEvent.GateOpeningDate), actorUserId, ct);

        if (plan.Archived)
            await seeding.ArchiveAsync(yearId, yearEvent.EventName, actorUserId, ct);
        else if (year.Status != plan.Status)
            await seeding.SetStatusAsync(yearId, plan.Status, actorUserId, ct);

        Task PlanAsync(Domain.BudgetGroup group, CategoryPlan category) => seeding.PlanCategoryAsync(
            group, category.Name, category.Allocated, category.Type,
            [
                .. category.Lines.Select(line => new BudgetLineItemDraft(
                    BudgetCategoryId: Guid.Empty, line.Description, line.Amount, ResponsibleTeamId: null, line.Notes,
                    line.DaysBeforeGate is { } days ? yearEvent.GateOpeningDate.PlusDays(-days) : null, line.VatRate)),
            ],
            actorUserId, ct);
    }

    /// <summary>1,400 tickets: a third on the first day, the rest evenly until the gate opens.</summary>
    private TicketingProjectionUpdate Projection(Guid ticketingGroupId, LocalDate gate)
    {
        var today = clock.GetCurrentInstant().InUtc().Date;
        // Two weeks from now, unless the gate is too close for that.
        var start = LocalDate.Min(today.PlusDays(14), gate.PlusDays(-28));
        return new TicketingProjectionUpdate(
            ticketingGroupId, start, gate,
            InitialSalesCount: 450,
            DailySalesRate: Math.Round(950m / Period.DaysBetween(start, gate), 1),
            AverageTicketPrice: 145m,
            VatRate: 10,
            StripeFeePercent: 1.50m,
            StripeFeeFixed: 0.25m,
            PlatformFeePercent: 3.00m);
    }

    /// <summary><paramref name="EventKey"/> names an event of Settings' story; null is the active event.</summary>
    private sealed record YearPlan(
        string Slug, string? EventKey, BudgetYearStatus Status, IReadOnlyList<CategoryPlan> Departments,
        IReadOnlyList<GroupPlan> Groups, decimal TicketRevenue = 0, decimal TicketFees = 0,
        IReadOnlyList<LinePlan>? SoldByHand = null, bool Archived = false);

    private sealed record GroupPlan(string Name, bool IsRestricted, IReadOnlyList<CategoryPlan> Categories);

    /// <summary>A department's <paramref name="Name"/> is its team's ledger key.</summary>
    private sealed record CategoryPlan(
        string Name, decimal Allocated, IReadOnlyList<LinePlan> Lines, ExpenditureType Type = ExpenditureType.OpEx);

    private sealed record LinePlan(string Description, decimal Amount, int VatRate, int? DaysBeforeGate, string? Notes = null);
}
