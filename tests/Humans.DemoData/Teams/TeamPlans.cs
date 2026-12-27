using Humans.DemoData.People;
using Humans.Roles.Contracts;

namespace Humans.DemoData.Teams;

/// <summary>
/// One team and who runs it. <paramref name="Key"/> is what the rest of the story calls it, <paramref name="Leads"/>
/// are people by role, and <paramref name="Size"/> counts everybody, leads included.
/// </summary>
internal sealed record TeamPlan(string Key, string Name, string? Parent, string About, string[] Leads, int Size)
{
    public bool RequiresApproval { get; init; }
    public bool IsHidden { get; init; }
    public bool IsSensitive { get; init; }
    public bool HasEarlyEntry { get; init; }
    public bool HasBudget { get; init; }
    public bool IsPromoted { get; init; }

    /// <summary>The local part of its Google group.</summary>
    public string? Group { get; init; }

    /// <summary>One coordinator seat more than there are coordinators.</summary>
    public bool LooksForLead { get; init; }

    public IReadOnlyList<JobPlan> Jobs { get; init; } = [];
}

/// <summary>A role inside a team besides coordinating it: <paramref name="Filled"/> of <paramref name="Seats"/> are taken.</summary>
internal sealed record JobPlan(string Name, string About, RolePeriod Period, SlotPriority Priority, int Seats, int Filled, int? Hours = null);

internal static class TeamPlans
{
    public const string Gate = "team:gate";
    public const string Infrastructure = "team:infrastructure";
    public const string Wellness = "team:wellness";
    public const string Ice = "team:ice";
    public const string SiteOperations = "team:site-operations";
    public const string Production = "team:production";
    public const string Werkhaus = "team:werkhaus";
    public const string Power = "team:power";
    public const string Consent = "team:consent";
    public const string Welfare = "team:welfare";
    public const string Ohana = "team:ohana";
    public const string IceBaby = "team:ice-baby";
    public const string Icemakers = "team:icemakers";
    public const string CityPlanning = "team:city-planning";

    /// <summary>Departments first, then the teams inside them.</summary>
    public static readonly IReadOnlyList<TeamPlan> All =
    [
        new(Gate, "Gate", null, "The first face people see. We check tickets, hand out wristbands and say **welcome home**.",
            ["gate-lead", "gate-second"], 22)
        {
            HasEarlyEntry = true, HasBudget = true, Group = "gate",
            Jobs =
            [
                new("Night captain", "Runs the gate from midnight to eight. Has the keys and the good torch.", RolePeriod.Event, SlotPriority.Critical, Seats: 2, Filled: 1, Hours: 24),
                new("Radio keeper", "Charges the radios and knows where all of them are.", RolePeriod.Event, SlotPriority.NiceToHave, Seats: 1, Filled: 1),
            ],
        },
        new(Infrastructure, "Infrastructure", null, "Shade, fences, water pipes and everything else that has to stand before anyone arrives.",
            ["infrastructure-lead", "infrastructure-second"], 16)
        {
            HasBudget = true, LooksForLead = true, Group = "infrastructure",
            Jobs = [new("Shade lead", "Plans the shade and leads the crew that puts it up.", RolePeriod.Build, SlotPriority.Critical, Seats: 1, Filled: 1, Hours: 80)],
        },
        new(Wellness, "Participant Wellness", null, "People who look after people. Three smaller teams do the work; this is where they meet.",
            ["wellness-lead"], 8) { HasBudget = true },
        new(Ice, "Ice and Water", null, "Two tonnes of ice a day, in the sun, with a wheelbarrow.\n\nTell us why you want to join: we work early.",
            ["ice-lead"], 8) { RequiresApproval = true },
        new(SiteOperations, "Site Operations", null, "We look after the site from the first stake to the last sweep.",
            ["site-lead"], 9)
        {
            HasBudget = true, Group = "site",
            Jobs = [new("Shift planner", "Keeps the shift list honest.", RolePeriod.YearRound, SlotPriority.Important, Seats: 1, Filled: 1, Hours: 60)],
        },
        new(Production, "Production & Logistics", null, "Vans, trucks, containers, forklifts, and one very long spreadsheet.",
            ["production-lead", "production-second"], 40)
        {
            HasBudget = true, Group = "production",
            Jobs = [new("Van driver", "Has a licence, a good back and patience.", RolePeriod.Build, SlotPriority.Important, Seats: 4, Filled: 2, Hours: 30)],
        },
        new(Werkhaus, "Werkhaus/Barrio", null, "The workshop barrio. Bring back the drill.", [], 5),
        new(Power, "Power", null, "Generators, cables and the red button.", ["power-lead"], 9)
        {
            HasBudget = true,
            Jobs = [new("Generator mechanic", "Can take a generator apart, and put it back together.", RolePeriod.Event, SlotPriority.Critical, Seats: 1, Filled: 0, Hours: 40)],
        },
        // The app's settings name this team by its slug: whoever is in it may change the map.
        new(CityPlanning, "City Planning", null, "We decide where everything goes, and then where it goes instead.", [NamedPeople.MapMaker], 4) { RequiresApproval = true },

        new(Consent, "Consent", Wellness, "We listen. Nobody outside this team sees who is in it without asking.", ["consent-lead"], 6)
        {
            RequiresApproval = true, IsSensitive = true,
        },
        new(Welfare, "Welfare", Wellness, "A quiet tent, tea, and somebody awake at four in the morning.", ["welfare-lead"], 9)
        {
            RequiresApproval = true, IsPromoted = true,
        },
        new(Ohana, "Ohana House", Wellness, "Rooms for people who need one.", ["ohana-lead"], 4) { IsHidden = true },
        new(IceBaby, "Ice Ice Baby", Ice, "The ice bar. One person so far.", ["ice-baby"], 1),
        new(Icemakers, "Icemakers", Ice, "We run the ice machines.", [], 5),
    ];

    public static TeamPlan Of(string key) => All.Single(team => string.Equals(team.Key, key, StringComparison.Ordinal));
}
