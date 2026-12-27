namespace Humans.DemoData.People;

/// <summary>How far somebody got in joining, by the day the app opens.</summary>
internal enum Standing
{
    /// <summary>Has a profile and signed everything.</summary>
    Active,

    /// <summary>Signed everything once, but not the version published last week.</summary>
    OldVersion,

    /// <summary>Has a profile and signed nothing.</summary>
    NotSigned,

    /// <summary>Known by address only, from a ticket or the newsletter.</summary>
    Imported,
}

/// <summary>
/// Somebody invented, before they join. The rest of the story calls them by <paramref name="Role"/>; everyone in the
/// app sees <paramref name="Burner"/>. <paramref name="Joined"/> is a day counted from the gate opening.
/// </summary>
internal sealed record Character(
    string Role, string Burner, string First, string Last, string Language, string City, string Country, int Joined)
{
    public Standing Standing { get; init; } = Standing.Active;

    /// <summary>Everything about them that only has to differ from person to person follows from this.</summary>
    public int Number { get; init; }

    public string Email => $"{Role}@example.org";
}
