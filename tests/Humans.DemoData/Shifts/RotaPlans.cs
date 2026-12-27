using System.Globalization;
using Humans.DemoData.Teams;
using Humans.Shifts.Contracts;
using NodaTime;

namespace Humans.DemoData.Shifts;

/// <summary>
/// One rota as its coordinator plans it: every shift needs <paramref name="Need"/> people and has room for
/// <paramref name="Cap"/>. <paramref name="Fill"/> is how much of that room is taken in the end. Days are counted from
/// the opening of the gate at the rota's own event.
/// </summary>
internal sealed record RotaPlan(string Team, string Name, RotaPeriod Period, int FirstDay, int LastDay, int Need, int Cap, double Fill)
{
    /// <summary>Start and hours of each shift of a day. None means one shift that takes the whole day.</summary>
    public IReadOnlyList<(string Start, double Hours)> Slots { get; init; } = [];

    public bool IsLastYear { get; init; }
    public ShiftPriority Priority { get; init; } = ShiftPriority.Normal;
    public bool NeedsApproval { get; init; }

    /// <summary>Volunteers can't see it yet: its coordinator is still planning.</summary>
    public bool IsHidden { get; init; }

    public string About { get; init; } = "";
    public string Practical { get; init; } = "";
    public IReadOnlyList<string> Tags { get; init; } = [];

    public string Key => $"rota:{(IsLastYear ? "last" : "this")}:{Team}:{Name}";

    public IEnumerable<ShiftPlan> Shifts => Enumerable.Range(FirstDay, LastDay - FirstDay + 1).SelectMany(day => Slots.Count == 0
        ? [new ShiftPlan(this, day, null, 24)]
        : Slots.Select(slot => new ShiftPlan(this, day, LocalTime.FromTimeOnly(TimeOnly.Parse(slot.Start, CultureInfo.InvariantCulture)), slot.Hours)));
}

/// <summary>One shift of a rota. Without a <paramref name="Start"/> it takes the whole day.</summary>
internal sealed record ShiftPlan(RotaPlan Rota, int Day, LocalTime? Start, double Hours)
{
    private double From => Day * 24 + (Start?.Hour ?? 0) + (Start?.Minute ?? 0) / 60.0;

    public bool Overlaps(ShiftPlan other) => From < other.From + other.Hours && other.From < From + Hours;
}

internal static class RotaPlans
{
    private const string Sun = "Working in the sun";
    private const string Shade = "Working in the shade";
    private const string Heavy = "Heavy lifting";
    private const string People = "Meeting new people";
    private const string Care = "Looking after folks";
    private const string Explore = "Exploring the site";
    private const string Feed = "Feeding and hydrating folks";

    /// <summary>
    /// From nearly full to empty, so every colour of the dashboard shows. The fullest come first: they get the first
    /// pick of the volunteers.
    /// </summary>
    public static readonly IReadOnlyList<RotaPlan> All =
    [
        new(TeamPlans.Power, "Generator watch", RotaPeriod.Event, 0, 6, Need: 1, Cap: 1, Fill: 1)
        {
            Slots = [("00:00", 8), ("08:00", 8), ("16:00", 8)], Priority = ShiftPriority.Essential,
            About = "Sit next to a generator and make sure it keeps humming.", Practical = "Bring a book and a torch. Meet at the power container.",
        },
        new(TeamPlans.Gate, "Ticket check", RotaPeriod.Event, 0, 6, Need: 2, Cap: 4, Fill: 0.9)
        {
            Slots = [("08:00", 4), ("12:00", 4), ("16:00", 4), ("20:00", 4)], Priority = ShiftPriority.Important, Tags = [People, Sun],
            About = "Check tickets, hand out wristbands, say **welcome home**.", Practical = "Be there ten minutes early for the briefing. Water and a hat.",
        },
        new(TeamPlans.Gate, "Night gate", RotaPeriod.Event, 0, 6, Need: 2, Cap: 2, Fill: 1)
        {
            Slots = [("00:00", 8)], Priority = ShiftPriority.Essential, NeedsApproval = true, Tags = [People],
            About = "For people who have done the gate before.", Practical = "Warm clothes. There is soup.",
        },
        new(TeamPlans.Gate, "Gate set-up", RotaPeriod.Build, -3, -1, Need: 4, Cap: 6, Fill: 0.85) { Tags = [Heavy, Sun] },
        new(TeamPlans.Ohana, "House keeping", RotaPeriod.Event, 0, 6, Need: 1, Cap: 2, Fill: 0.85) { Slots = [("10:00", 4)], Tags = [Care] },
        new(TeamPlans.Icemakers, "Machine watch", RotaPeriod.Event, 0, 6, Need: 1, Cap: 2, Fill: 0.9) { Slots = [("10:00", 2), ("16:00", 2)], Tags = [Shade] },
        new(TeamPlans.Welfare, "Quiet tent", RotaPeriod.Event, 0, 6, Need: 2, Cap: 3, Fill: 0.6)
        {
            Slots = [("08:00", 6), ("14:00", 6), ("20:00", 6)], Priority = ShiftPriority.Important, Tags = [Care, Shade],
            About = "Tea, blankets and somebody who listens.",
        },
        new(TeamPlans.Production, "Unloading", RotaPeriod.Build, -14, -1, Need: 4, Cap: 7, Fill: 0.55) { Tags = [Heavy, Sun], Practical = "Gloves and closed shoes, or no shift." },
        new(TeamPlans.Infrastructure, "Shade and fences", RotaPeriod.Build, -21, -1, Need: 6, Cap: 9, Fill: 0.5)
        {
            Priority = ShiftPriority.Essential, Tags = [Heavy, Sun],
            About = "Poles, ropes and a lot of cloth. We teach you everything.", Practical = "Stay at least three days, please. Food and a place to camp are included.",
        },
        new(TeamPlans.SiteOperations, "Marking the site", RotaPeriod.Build, -25, -16, Need: 2, Cap: 4, Fill: 0.55) { Tags = [Explore, Sun] },
        new(TeamPlans.SiteOperations, "Site rounds", RotaPeriod.Event, 0, 6, Need: 2, Cap: 3, Fill: 0.55)
        {
            Slots = [("10:00", 3), ("16:00", 3), ("22:00", 3)], Tags = [Explore, People],
            About = "Walk the site in pairs and fix, move or report what you find.",
        },
        new(TeamPlans.Ice, "Ice run", RotaPeriod.Event, 0, 6, Need: 4, Cap: 6, Fill: 0.45)
        {
            Slots = [("06:00", 3)], Priority = ShiftPriority.Important, NeedsApproval = true, Tags = [Heavy, Feed],
            About = "The ice arrives at six. So do we.",
        },
        new(TeamPlans.Infrastructure, "Repairs", RotaPeriod.Event, 0, 6, Need: 2, Cap: 3, Fill: 0.4) { Slots = [("09:00", 3), ("18:00", 3)] },
        new(TeamPlans.Consent, "Consent patrol", RotaPeriod.Event, 0, 6, Need: 2, Cap: 3, Fill: 0.35)
        {
            Slots = [("20:00", 4), ("00:00", 4)], Priority = ShiftPriority.Essential, NeedsApproval = true, Tags = [Care, People],
            About = "Two people, two vests, two ears each.", Practical = "Needs the half-day training in the week before.",
        },
        new(TeamPlans.Production, "Depot", RotaPeriod.All, -5, 8, Need: 1, Cap: 2, Fill: 0.3) { About = "Lend tools, and get them back." },
        new(TeamPlans.Infrastructure, "Everything down", RotaPeriod.Strike, 7, 14, Need: 8, Cap: 12, Fill: 0.2) { Priority = ShiftPriority.Essential, Tags = [Heavy, Sun] },
        new(TeamPlans.SiteOperations, "Last sweep", RotaPeriod.Strike, 7, 10, Need: 6, Cap: 15, Fill: 0.2) { Tags = [Explore, Sun], About = "We leave nothing behind, not even glitter." },
        new(TeamPlans.Gate, "Take the gate down", RotaPeriod.Strike, 7, 8, Need: 3, Cap: 5, Fill: 0.2),
        new(TeamPlans.IceBaby, "Ice bar", RotaPeriod.Event, 0, 6, Need: 1, Cap: 2, Fill: 0) { Slots = [("14:00", 4), ("18:00", 4)], Tags = [Feed, People] },
        new(TeamPlans.Production, "Loading", RotaPeriod.Strike, 8, 12, Need: 5, Cap: 8, Fill: 0) { IsHidden = true },

        new(TeamPlans.Gate, "Ticket check", RotaPeriod.Event, 0, 6, Need: 2, Cap: 3, Fill: 0.8) { IsLastYear = true, Slots = [("08:00", 4), ("14:00", 4), ("20:00", 4)] },
        new(TeamPlans.Infrastructure, "Shade and fences", RotaPeriod.Build, -14, -1, Need: 4, Cap: 6, Fill: 0.6) { IsLastYear = true, Priority = ShiftPriority.Essential },
        new(TeamPlans.SiteOperations, "Last sweep", RotaPeriod.Strike, 7, 10, Need: 4, Cap: 6, Fill: 0.5) { IsLastYear = true },
    ];
}
