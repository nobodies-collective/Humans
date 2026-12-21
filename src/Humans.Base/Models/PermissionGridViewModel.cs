namespace Humans.Base.Models;

/// <summary>One declared permission as a grid checkbox: its key, short label, what it lets a person do, and whether it is held.</summary>
public sealed record PermissionGridCell(string Key, string Title, string Blurb, bool Checked);

/// <summary>One noun of the grid. A verb the noun does not declare is null and has no checkbox.</summary>
public sealed record PermissionGridRow(string Noun, PermissionGridCell? View, PermissionGridCell? Manage, PermissionGridCell? Admin)
{
    /// <summary>The noun for display: <c>EarlyEntry</c> reads "Early entry".</summary>
    public string NounLabel { get; } = Humanize(Noun);

    /// <summary>The cells that exist, in column order.</summary>
    public IEnumerable<PermissionGridCell> Cells => new[] { View, Manage, Admin }.OfType<PermissionGridCell>();

    private static string Humanize(string noun) =>
        string.Concat(noun.Select((c, i) => i == 0 ? char.ToUpperInvariant(c).ToString() : char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : c.ToString()));

    /// <summary>Manage is held, so View is too and the grid shows it as included.</summary>
    public bool ViewIncluded => Manage is { Checked: true };
}

/// <summary>
/// The model of <c>_PermissionGrid</c>: one row per noun, columns View / Manage / Admin, a checkbox only where the
/// key is declared. Every checkbox posts under <paramref name="FieldName"/> with its key as the value.
/// </summary>
/// <param name="FieldName">The form field every checkbox posts under.</param>
/// <param name="IdPrefix">Prefixes the checkbox ids so two grids on one page do not collide.</param>
/// <param name="Rows">The nouns, from <see cref="Group"/>.</param>
/// <param name="NounHeader">Heading of the noun column.</param>
/// <param name="ViewHeader">Heading of the View column.</param>
/// <param name="ManageHeader">Heading of the Manage column.</param>
/// <param name="AdminHeader">Heading of the Admin column.</param>
/// <param name="Included">The note under View when Manage is ticked, such as "Included".</param>
public sealed record PermissionGridViewModel(
    string FieldName,
    string IdPrefix,
    IReadOnlyList<PermissionGridRow> Rows,
    string NounHeader,
    string ViewHeader,
    string ManageHeader,
    string AdminHeader,
    string Included)
{
    /// <summary>Groups cells into rows by the key's noun, ordered by noun. The key's verb must be View, Manage or Admin.</summary>
    public static IReadOnlyList<PermissionGridRow> Group(IEnumerable<PermissionGridCell> cells) =>
        [.. cells
            .GroupBy(c => Split(c.Key).Noun, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new PermissionGridRow(
                g.Key,
                Find(g, "View"),
                Find(g, "Manage"),
                Find(g, "Admin")))];

    private static PermissionGridCell? Find(IEnumerable<PermissionGridCell> cells, string verb) =>
        cells.FirstOrDefault(c => string.Equals(Split(c.Key).Verb, verb, StringComparison.Ordinal));

    private static (string Noun, string Verb) Split(string key)
    {
        var dot = key.LastIndexOf('.');
        var verb = dot < 0 ? string.Empty : key[(dot + 1)..];
        return verb is "View" or "Manage" or "Admin"
            ? (key[..dot], verb)
            : throw new ArgumentException($"Permission key '{key}' is not <Noun>.View, .Manage or .Admin.", nameof(key));
    }
}
