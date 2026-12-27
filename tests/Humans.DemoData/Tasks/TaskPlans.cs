using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Teams;
using Humans.Tasks.Domain;
using Humans.Teams.Contracts;

namespace Humans.DemoData.Tasks;

/// <summary>
/// Something a team's coordinator writes on the list on <paramref name="Day"/>. It starts and is due so many days from
/// its event's gate opening, and needs <paramref name="Seats"/> people.
/// </summary>
internal sealed record TaskPlan(int Day, string Team, string Title, string? About, int? Start, int? Due, SlotPriority Priority, int Seats)
{
    /// <summary>Null when it has nothing to do with an event.</summary>
    public string? Event { get; init; } = EventScenes.ThisYear;

    /// <summary>The days are on the calendar and stay there when the event moves.</summary>
    public bool IsFixed { get; init; }

    /// <summary>This many members of the team are on it, put there by the coordinator.</summary>
    public int Given { get; init; }

    /// <summary>People who take it themselves, or ask for it when <see cref="Because"/> says why they have to ask.</summary>
    public string[] TakenBy { get; init; } = [];

    public string? Because { get; init; }

    /// <summary>Somebody who asked, and what the coordinator answered.</summary>
    public (string Who, string Why)? TurnedDown { get; init; }

    public bool IsHidden { get; init; }

    /// <summary>Titles of what has to be finished first.</summary>
    public string[] After { get; init; } = [];

    /// <summary>How it went.</summary>
    public (int Day, TaskItemStatus Status, string? Note)[] Then { get; init; } = [];
}

/// <summary>
/// Last year's list is finished, apart from what was given up. On this year's, some things are done, a few are stuck on
/// each other, and most still look for somebody.
/// </summary>
internal static class TaskPlans
{
    private const SlotPriority Critical = SlotPriority.Critical;
    private const SlotPriority Important = SlotPriority.Important;
    private const SlotPriority Nice = SlotPriority.NiceToHave;

    private const string Fence = "Mark out the fence line";
    private const string Tanks = "Fill and test the water tanks";
    private const string Signs = "Print and hang the gate signs";

    public static readonly IReadOnlyList<TaskPlan> All =
    [
        Old(-470, TeamPlans.Gate, "Buy wristbands", "Three colours. Fabric, not plastic.", -60, -45, 1, given: 1),
        Old(-458, TeamPlans.Infrastructure, "Rent the fence", "Ask two companies for a price.", -50, -30, 2, given: 2),
        Old(-460, TeamPlans.Power, "Draw the power plan", "Who needs how much, and where the cables go.", -60, -25, 1, given: 1),
        Old(-455, TeamPlans.SiteOperations, "Paint the signs", "Four languages and one arrow.", -30, -8, 4, given: 3),
        Old(-386, TeamPlans.Production, "Find a second forklift driver", "Somebody with a licence, please.", null, -10, 1, given: 0) with
        {
            Then = [(-377, TaskItemStatus.Cancelled, null)],
        },
        Old(-440, TeamPlans.Wellness, "Sew cushions for the quiet tent", null, -40, -3, 5, given: 4),

        new(-215, TeamPlans.Gate, Fence, "Walk the perimeter with the site plan and flag every corner.", -95, -45, Critical, 3)
        {
            Given = 2, Then = [(-94, TaskItemStatus.InProgress, null)],
        },
        new(-214, TeamPlans.Gate, Signs, "Needs the fence line done first, so we know where the queue goes.", -30, -5, Important, 2)
        {
            Given = 1, After = [Fence],
        },
        new(-200, TeamPlans.Gate, "Ask for prices for ten radios", "With chargers and spare batteries. Last year two of them were dead on day one.", -200, -120, Important, 1)
        {
            Given = 1, Then = [(-140, TaskItemStatus.InProgress, null), (-121, TaskItemStatus.Done, null)],
        },
        new(-190, TeamPlans.Infrastructure, Tanks, "Check that every tank holds water before the build crew arrives.\n\n- Tank 3 leaked last year\n- Bring the long hose", -28, -26, Critical, 4)
        {
            Given = 1, TakenBy = [NamedPeople.Keen], Then = [(-79, TaskItemStatus.Blocked, "The water company wants a new contract first. Pulley calls them on Monday.")],
        },
        new(-190, TeamPlans.Infrastructure, "Hand the site over to the build crew", "Needs the fence line marked and the water tanks tested.", null, -25, Important, 1)
        {
            After = [Fence, Tanks],
        },
        new(-185, TeamPlans.Infrastructure, "Measure the kitchen for new shade", "The old cloth is two metres short. Take the long tape and somebody tall.", -90, -74, Important, 2)
        {
            Given = 2, Then = [(-88, TaskItemStatus.InProgress, null), (-76, TaskItemStatus.Done, null)],
        },
        new(-183, TeamPlans.Infrastructure, "Count the tent pegs", "Everybody says we have enough. Nobody has counted.", null, -80, Nice, 1),
        new(-180, TeamPlans.Power, "Pianifica la distribuzione elettrica", "Bozza interna: la pubblichiamo quando i numeri tornano.", null, -40, Important, 1)
        {
            Given = 1, IsHidden = true, Then = [(-100, TaskItemStatus.InProgress, null)],
        },
        new(-178, TeamPlans.Power, "Service the big generator", "Oil, filters and the strange noise.", -50, -35, Critical, 2),
        new(-170, TeamPlans.SiteOperations, "Hablar con los vecinos", "Tres casas y una granja. Llevar pan, mapas y el teléfono de guardia.", -75, -60, Critical, 2)
        {
            Given = 1, IsFixed = true, TakenBy = [NamedPeople.Volunteer], Then = [(-73, TaskItemStatus.InProgress, null)],
        },
        new(-168, TeamPlans.SiteOperations, "Order bin bags that do not tear",
            "The cheap ones tore. We spent an evening picking glitter out of the grass, one piece at a time, so please spend the extra eleven euros.", null, -50, Nice, 1)
        {
            Then = [(-90, TaskItemStatus.Blocked, "Waiting for the budget line.")],
        },
        new(-165, TeamPlans.Production, "Book the vans for the build", "Four vans, two of them with a hook.", -80, -65, Critical, 1)
        {
            Given = 1, Then = [(-79, TaskItemStatus.InProgress, null)],
        },
        new(-164, TeamPlans.Production, "Fahrplan für den Pendelbus schreiben", "Bahnhof – Gelände, zweimal am Tag.", -60, -21, Important, 2),
        new(-160, TeamPlans.Production, "Rent a crane", null, null, -100, Important, 1)
        {
            Then = [(-130, TaskItemStatus.Cancelled, null)],
        },
        new(-150, TeamPlans.Welfare, "Set up the welfare tent", "Tent, cots and the first-aid box.", 0, 1, Critical, 3)
        {
            Because = "People will be having a bad day in there. We talk to everybody before they join.",
            TakenBy = ["person-115", NamedPeople.Volunteer], TurnedDown = ("person-129", "Thank you! We need somebody who can stay both days."),
        },
        new(-149, TeamPlans.Wellness, "Plan the thank-you evening", "Not tied to an event. Somewhere warm, with a stage.", null, -35, SlotPriority.None, 2)
        {
            Event = null, IsFixed = true,
        },
        new(-148, TeamPlans.Wellness, "Sort out the lost-property box", "Nobody has picked a date for this yet.", null, null, Nice, 1) { Event = null },
        new(-120, TeamPlans.Ice, "Find a second freezer", "Second-hand is fine, if it closes.", null, -20, Important, 1) { TakenBy = ["person-102"] },
        new(-95, TeamPlans.Consent, "Update the phone rota", "Who answers, on which night.", -30, -10, Critical, 1) { Given = 1, IsHidden = true },
        new(-85, TeamPlans.SiteOperations, "Write down what we learned last year", "One page. Next year's crew will thank you.", null, 200, Nice, 1) { Event = EventScenes.ThisYear, TakenBy = [NamedPeople.LongName] },
        new(-84, TeamPlans.Infrastructure, "Ask the farmer about the second field", "Before anybody draws it on a map.", null, -40, Important, 1) { Event = EventScenes.NextYear },
    ];

    /// <summary>One of last year's, finished on the day it was due.</summary>
    private static TaskPlan Old(int day, string team, string title, string? about, int? start, int due, int seats, int given) =>
        new(day, team, title, about, start, due, SlotPriority.Important, seats)
        {
            Event = EventScenes.LastYear,
            Given = given,
            Then = [(-365 + due, TaskItemStatus.Done, null)],
        };
}
