using Humans.DemoData.Events;
using Humans.DemoData.People;

namespace Humans.DemoData.Grants;

/// <summary>
/// Something people are entitled to at <paramref name="Event"/>, set up on <paramref name="Day"/> and given to the
/// people in <paramref name="To"/>, named by role, on that evening.
/// </summary>
internal sealed record EntitlementPlan(string Name, int Day, string Event, string Entitles, string Description, params string[] To)
{
    /// <summary>The part of the app that decides who gets it. Null: its managers do.</summary>
    public string? Source { get; init; }

    public string[] Managers { get; init; } = [];

    /// <summary>The last day it is worth something.</summary>
    public int? Until { get; init; }

    public int? ClosedOn { get; init; }

    /// <summary>Given later, and maybe for a shorter time.</summary>
    public IReadOnlyList<LatePlan> Later { get; init; } = [];

    public IReadOnlyList<LossPlan> Lost { get; init; } = [];
}

internal sealed record LatePlan(string Who, int Day, int? Until = null);

/// <summary>What they read about it, too.</summary>
internal sealed record LossPlan(string Who, int Day, string Reason);

internal static class GrantPlans
{
    public const string LowIncome = "low-income";
    public const string YoungAdult = "young-adult";

    public static readonly EntitlementPlan CheapTicket = new("Low income ticket", -131, EventScenes.ThisYear, "a ticket at the low income price",
        "For whoever tells us the full price is too much. We take their word for it.", "consent-lead", NamedPeople.Volunteer, NamedPeople.LeavingToo)
    {
        Source = LowIncome,
        Later = [new(NamedPeople.Twice, -95)],
        Lost = [new(NamedPeople.LeavingToo, -101, "You wrote that you found work and don't need it any more. Thank you for telling us.")],
    };

    public static readonly EntitlementPlan Under26 = new("Under 26", -131, EventScenes.ThisYear, "a ticket at the price for people under 26",
        "The app checks the age itself. Nobody here sees the document.")
    { Source = YoungAdult };

    public static readonly EntitlementPlan BuildCrew = new("Build crew", -131, EventScenes.ThisYear, "a ticket at the crew price, and a place on site from the first day of the build",
        "At least six days of building. The infrastructure team keeps the list.", "infrastructure-lead", "infrastructure-second", "power-lead", "site-lead", "production-lead", NamedPeople.Keen)
    {
        Managers = ["infrastructure-lead", "infrastructure-second"],
        Until = 7,
        // Two come for one weekend of the test camp only.
        Later = [new("production-second", -104, Until: -96), new("gate-second", -104, Until: -96), new(NamedPeople.LongName, -87), new("ice-lead", -79, Until: -5)],
        Lost = [new("site-lead", -83, "You said you can only come once the gate is open. See you then.")],
    };

    public static readonly IReadOnlyList<EntitlementPlan> All =
    [
        new("Low income ticket, last year", -548, EventScenes.LastYear, "a ticket at the low income price",
            "For whoever tells us the full price is too much.", NamedPeople.Leaving, "consent-lead")
        {
            Source = LowIncome, Until = -360, ClosedOn = -355,
            Later = [new(NamedPeople.Twice, -470)],
        },
        new("Build crew, last year", -440, EventScenes.LastYear, "a place on site from the first day of the build",
            "At least six days of building.", "infrastructure-lead", "power-lead", "site-lead", "production-lead", NamedPeople.Keen, NamedPeople.FormerOrganiser)
        {
            Managers = ["infrastructure-lead"], Until = -345, ClosedOn = -340,
            Lost = [new("site-lead", -392, "Broken wrist. Get well first.")],
        },

        CheapTicket,
        Under26,
        BuildCrew,
        new("Workshop givers", -118, EventScenes.ThisYear, "two drinks a day at the bar of the workshop tent", "For whoever teaches something. Ask Tetris who is on the programme.", "power-lead", "ice-lead"),
        new("Strike crew", -74, EventScenes.ThisYear, "staying on site for four days after the gate closes, meals included",
            "Whoever stays to take it all down again. We fill this in the last month.")
            { Managers = ["site-lead"], Until = 14 },
    ];
}
