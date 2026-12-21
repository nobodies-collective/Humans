namespace Humans.Base.Models;

/// <summary>One declared permission as a grid checkbox: its key, short label, what it lets a person do, whether it is held, and the localized name of its noun when the declaring section gave one.</summary>
public sealed record PermissionGridCell(string Key, string Title, string Blurb, bool Checked, string? NounName = null);

/// <summary>One noun of the grid. A verb the noun does not declare is null and has no checkbox.</summary>
/// <param name="Noun">The noun in the keys, such as <c>Surveys</c>.</param>
/// <param name="Label">The noun's localized name; the key's noun when the section gave none.</param>
/// <param name="View">The View checkbox, if the noun declares one.</param>
/// <param name="Manage">The Manage checkbox, if the noun declares one.</param>
/// <param name="Admin">The Admin checkbox, if the noun declares one.</param>
public sealed record PermissionGridRow(string Noun, string Label, PermissionGridCell? View, PermissionGridCell? Manage, PermissionGridCell? Admin)
{
    /// <summary>The cells that exist, in column order.</summary>
    public IEnumerable<PermissionGridCell> Cells => new[] { View, Manage, Admin }.OfType<PermissionGridCell>();
}

/// <summary>
/// The model of <c>_PermissionGrid</c>: a row per noun, columns View / Manage / Admin, a checkbox only where the
/// key is declared. A noun with one key shows that permission's own text; a noun with several shows its name over a line per key. Every checkbox posts under <paramref name="FieldName"/> with its key as the value.
/// </summary>
/// <param name="FieldName">The form field every checkbox posts under.</param>
/// <param name="IdPrefix">Prefixes the checkbox ids so two grids on one page do not collide.</param>
/// <param name="Rows">The nouns, from <see cref="Group"/>.</param>
/// <param name="ViewHeader">Heading of the View column.</param>
/// <param name="ManageHeader">Heading of the Manage column.</param>
/// <param name="AdminHeader">Heading of the Admin column.</param>
public sealed record PermissionGridViewModel(
    string FieldName,
    string IdPrefix,
    IReadOnlyList<PermissionGridRow> Rows,
    string ViewHeader,
    string ManageHeader,
    string AdminHeader)
{
    /// <summary>Groups cells into rows by the key's noun, ordered by noun. The key's verb must be View, Manage or Admin.</summary>
    public static IReadOnlyList<PermissionGridRow> Group(IEnumerable<PermissionGridCell> cells) =>
        [.. cells
            .GroupBy(c => Split(c.Key).Noun, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new PermissionGridRow(
                g.Key,
                g.Select(c => c.NounName).FirstOrDefault(n => n is not null) ?? g.Key,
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
