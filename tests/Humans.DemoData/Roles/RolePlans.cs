using Humans.DemoData.Teams;
using Humans.Roles.Contracts;

namespace Humans.DemoData.Roles;

/// <summary>
/// A role the teams admin adds on <paramref name="Day"/>, once the coordinators have described theirs.
/// <paramref name="Seats"/> says how badly each seat needs somebody, and the first <paramref name="Filled"/> are taken.
/// </summary>
internal sealed record RolePlan(int Day, string Team, string Name, string? About, RolePeriod Period, SlotPriority[] Seats, int Filled, int? Hours)
{
    /// <summary>Its address, when the name makes a bad one.</summary>
    public string? Address { get; init; }

    /// <summary>What whoever has it may do in the app for that team.</summary>
    public string[] Allows { get; init; } = [];

    /// <summary>The local part of its own Google group.</summary>
    public string? Group { get; init; }

    /// <summary>Only the team itself sees it.</summary>
    public bool IsPrivate { get; init; }

    /// <summary>The last holder gives it back after a while, so somebody new can take it.</summary>
    public bool ChangesHands { get; init; }

    /// <summary>The holder steps down on the day itself.</summary>
    public StepDownPlan? StepsDown { get; init; }
}

/// <summary>Without a <paramref name="RunBook"/> the role still has none.</summary>
internal sealed record StepDownPlan(int Day, string? RunBook);

internal static class RolePlans
{
    private const SlotPriority Critical = SlotPriority.Critical;
    private const SlotPriority Important = SlotPriority.Important;
    private const SlotPriority Nice = SlotPriority.NiceToHave;

    public static readonly IReadOnlyList<RolePlan> All =
    [
        new(-210, TeamPlans.SiteOperations, "Shift desk",
            "Answers people who can't make their shift, and finds somebody who can.\n\nYou can change every shift of the team, so please write down why.",
            RolePeriod.Event, [Critical, Important], Filled: 1, Hours: 30) { Allows = ["Shifts.Manage"], Group = "shift-desk" },
        new(-205, TeamPlans.Infrastructure, "Order desk", "Orders what the build needs, keeps the receipts and warns before the money runs out.",
            RolePeriod.YearRound, [Important], Filled: 1, Hours: 45) { Allows = ["Budget.Manage", "Expenses.Manage"], Group = "infrastructure-orders", StepsDown = new(-73, RunBook: null) },
        new(-160, TeamPlans.Wellness, "Listening post", "Takes calls about people having a hard time. Private, so nobody is stopped on the way to the showers.",
            RolePeriod.Event, [Important, Important, Nice, Nice], Filled: 2, Hours: 16) { IsPrivate = true },
        new(-118, TeamPlans.Gate, "Radio operator", "Keeps the gate in touch with the rest of the site: writes down every call, passes it on and knows who is on duty.",
            RolePeriod.Event, [Critical, Critical, Important], Filled: 1, Hours: 24) { ChangesHands = true },
        new(-117, TeamPlans.SiteOperations, "Strike lead", "Leaves the site as we found it. Leads the last crew on the land, from the first tent down to the final sweep.",
            RolePeriod.Strike, [Critical], Filled: 0, Hours: 50),
        new(-116, TeamPlans.Power, "Night electrician", "Reperibile di notte durante il montaggio. Serve qualcuno che resti calmo al buio.",
            RolePeriod.Build, [Important, Nice], Filled: 1, Hours: 35)
        {
            StepsDown = new(-80, """
                ## In corso
                Il quadro vicino alla cucina scatta quando piove. Il pezzo nuovo è ordinato.

                ## Dove si trova
                Gli schemi sono nella cartella del team, il tester è nel container blu.

                ## Da sapere
                Porta due torce. Una finisce sempre in prestito.
                """),
        },
        new(-114, TeamPlans.Ice, "Drinking water and tap inspector", "Tests the taps every morning and writes the result on the board next to them.",
            RolePeriod.Event, [Nice], Filled: 0, Hours: 8) { Address = "taps" },
        new(-110, TeamPlans.Welfare, "Teekanne vom Dienst", "Sorgt dafür, dass immer heißes Wasser da ist. Klingt klein, ist es nicht.",
            RolePeriod.Event, [Nice, Nice], Filled: 2, Hours: 12)
        {
            StepsDown = new(-75, """
                - Die zweite Kanne tropft. Eine neue ist bestellt und kommt zum Lager.
                - Tee und Becher stehen im Regal hinter dem Zelt, ganz unten.
                - Die Küche gibt uns morgens heißes Wasser.
                - Um vier Uhr nachts wollen alle gleichzeitig Tee.
                """),
        },
        new(-92, TeamPlans.Production, "Truck booker", About: null, RolePeriod.YearRound, [SlotPriority.None], Filled: 0, Hours: null),
    ];
}
