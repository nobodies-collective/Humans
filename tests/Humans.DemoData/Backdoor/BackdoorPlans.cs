using Humans.Backdoor.OAuth;
using Humans.DemoData.People;

namespace Humans.DemoData.Backdoor;

/// <summary>A key somebody made for a script of their own. Whoever only looks after tasks has theirs for thirty days.</summary>
internal sealed record KeyPlan(int Day, string Owner, string Label)
{
    public IReadOnlyList<int> UsedOn { get; init; } = [];
    public int? RotatedOn { get; init; }
    public int? RevokedOn { get; init; }
}

/// <summary>An app somebody signed in to with their Humans account.</summary>
internal sealed record ConnectionPlan(int Day, string Person, BackdoorOAuthClient App, int? RevokedOn = null);

internal static class BackdoorPlans
{
    /// <summary>Known by its web address only, as most apps are.</summary>
    private static readonly BackdoorOAuthClient NotesApp =
        new("https://notes.example.org/oauth/client.json", "Notes", ["https://notes.example.org/oauth/callback"]);

    public static readonly IReadOnlyList<KeyPlan> Keys =
    [
        new(-420, NamedPeople.Founder, "Read the logs on my laptop") { UsedOn = [-419, -192, -190, -71], RotatedOn = -191 },
        // Left the board since, so it no longer opens anything.
        new(-310, NamedPeople.FormerOrganiser, "Issue queue in my spreadsheet") { UsedOn = [-309, -288] },
        new(-212, NamedPeople.Founder, "Issue triage") { UsedOn = [-211, -140, -72] },
        new(-205, "secretary", "What came in this week, for the Monday meeting") { UsedOn = [-203, -77] },
        new(-160, "treasurer", "Compare expenses with the books") { UsedOn = [-158], RevokedOn = -95 },
        new(-150, "site-lead", "Load the build list from the spreadsheet") { UsedOn = [-149] },
        new(-84, "site-lead", "Build list, second try") { UsedOn = [-83] },
        new(-73, "chair", "Notes for the annual report"),
    ];

    public static readonly IReadOnlyList<ConnectionPlan> Connections =
    [
        new(-228, NamedPeople.Founder, BackdoorOAuthClients.ClaudeTypedId),
        new(-176, "person-075", BackdoorOAuthClients.ClaudeTypedId, RevokedOn: -120),
        new(-131, "gate-lead", BackdoorOAuthClients.ClaudeTypedId),
        new(-118, "person-043", NotesApp),
        new(-92, "person-027", BackdoorOAuthClients.ClaudeTypedId),
        new(-79, "secretary", NotesApp),
    ];
}
