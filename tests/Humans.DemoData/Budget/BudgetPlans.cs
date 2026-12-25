using Humans.Budget.Contracts;
using Humans.DemoData.Events;
using Humans.DemoData.Teams;

namespace Humans.DemoData.Budget;

/// <summary>
/// One event's budget, made on <paramref name="Day"/>; its gate opens <paramref name="Years"/> years from this year's.
/// Money going out is negative, as the app writes it. A department is named by its team's key and its own coordinator
/// fills it in; everything else is up to the treasurer.
/// </summary>
internal sealed record BudgetPlan(string Event, int Years, int Day, CategoryPlan[] Departments, GroupPlan[] Groups)
{
    public decimal TicketSales { get; init; }
    public decimal TicketFees { get; init; }

    /// <summary>Sales from before the app sold tickets itself.</summary>
    public LinePlan[] SoldByHand { get; init; } = [];
}

internal sealed record GroupPlan(string Name, bool IsRestricted, CategoryPlan[] Categories);

internal sealed record CategoryPlan(string Name, decimal Amount, LinePlan[] Lines, ExpenditureType Type = ExpenditureType.OpEx);

/// <summary>Expected <paramref name="DaysBefore"/> days before the gate opens; null when nobody knows yet.</summary>
internal sealed record LinePlan(string What, decimal Amount, int Vat, int? DaysBefore, string? Notes = null);

internal static class BudgetPlans
{
    private const string Shared = "Shared services";

    public static readonly BudgetPlan First = new(EventScenes.First, Years: -2, Day: -785, [],
    [
        new("The event", IsRestricted: false,
        [
            new("Power", -900m, [new("Extension leads", -240m, 21, 3)]),
            new("Food", -600m, [new("Paella for sixty", -585m, 10, 0)]),
        ]),
    ]);

    public static readonly BudgetPlan LastYear = new(EventScenes.LastYear, Years: -1, Day: -610,
    [
        new(TeamPlans.Gate, -4600m, [new("Radio hire", -1150m, 21, 20), new("Wristbands", -355m, 21, 45)]),
        new(TeamPlans.Infrastructure, -21000m, [new("Fence hire", -10400m, 21, 30), new("Toilets", -7900m, 21, 12)]),
        new(TeamPlans.Power, -8200m, [new("Generator hire", -6900m, 21, 8)]),
        new(TeamPlans.Production, -7500m, [new("Van hire", -6980m, 21, 21)]),
        new(TeamPlans.SiteOperations, -2400m, [new("Signs", -1020m, 21, 25), new("Brooms, bags and gloves", -365.40m, 21, 6)]),
        new(TeamPlans.Wellness, -3000m, [new("A big tent and a lot of tea", -2870m, 21, 14)]),
    ],
    [
        new(Shared, IsRestricted: true, [new("Insurance and permits", -7200m, [new("Event insurance", -4500m, 0, 60)])]),
    ])
    {
        TicketSales = 48000m,
        TicketFees = -1600m,
        SoldByHand = [new("Tickets sold", 49300m, 10, 30, "Total from the old ticket shop.")],
    };

    /// <summary>One department over its amount, one exactly on it, one well under and one that has planned nothing.</summary>
    public static readonly BudgetPlan ThisYear = new(EventScenes.ThisYear, Years: 0, Day: -290,
    [
        new(TeamPlans.Gate, -5800m,
        [
            new("Radio hire, ten sets", -1240m, 21, 20, "Includes chargers and spare batteries."),
            new("Wristbands", -386.50m, 21, 45),
            new("Shade and benches for the queue", -2600m, 21, 15, "Last year people waited an hour in the sun."),
            new("Night lights", -688.50m, 21, 10),
            new("Coffee for the night crew", -885m, 10, 2),
        ]),
        new(TeamPlans.Infrastructure, -24000m,
        [
            new("Fence hire", -11400m, 21, 30, "Two kilometres, with gates for trucks."),
            new("Toilets", -9650m, 21, 12, "One more than last year. Over our amount, to discuss."),
            new("Containers and crane", -4900m, 21, 28),
        ]),
        new(TeamPlans.Power, -15000m,
        [
            new("Battery bank", -4800m, 21, 50, "Ours to keep, so it counts as an investment."),
            new("Cables and boxes", -1650m, 21, 35),
            new("Generator hire", -2550m, 21, 8),
        ], ExpenditureType.CapEx),
        new(TeamPlans.Production, -9000m,
        [
            new("Van hire", -4350m, 21, 21),
            new("Fuel", -1900m, 21, DaysBefore: null),
            new("Tolls and parking", -280m, 0, 5),
        ]),
        new(TeamPlans.SiteOperations, -3200m,
        [
            new("Signs", -640m, 21, 25),
            new("Tools, to replace the broken ones", -890.40m, 21, 40),
            new("Brooms, bags and gloves", -310m, 21, 6),
        ]),
        new(TeamPlans.Wellness, -3600m, []),
    ],
    [
        new(Shared, IsRestricted: true,
        [
            new("Insurance and permits", -8500m,
            [
                new("Event insurance", -4800m, 0, 60, "Public liability and hired equipment."),
                new("Municipal permits", -1900m, 0, 75),
                new("Safety plan", -1150m, 21, 55),
            ]),
            new("Reserve", -6000m, [new("Accessibility", -1500m, 21, 18, "Ramps, and a quiet place to charge a wheelchair.")]),
        ]),
        new("Community income", IsRestricted: false,
        [
            new("Barrio contributions", 14000m, [new("First round", 8400m, 21, 40), new("Second round", 4150m, 21, 15)]),
            new("Shirts and mugs", 3000m, [new("Sales at the event", 2600m, 21, 0)]),
        ]),
        new("Ideas for later", IsRestricted: false, []),
    ])
    {
        TicketSales = 58000m,
        TicketFees = -1900m,
    };

    /// <summary>Only the big things, so nobody has filled in anything else.</summary>
    public static readonly BudgetPlan NextYear = new(EventScenes.NextYear, Years: 1, Day: -88,
    [
        new(TeamPlans.Infrastructure, -25000m, [new("Fence hire", -11900m, 21, 30, "Quote from this year, plus a little.")]),
        new(TeamPlans.Gate, -6000m, []),
    ], []);
}
