using System.Globalization;

namespace Humans.Store.Domain;

/// <summary>A country an invoice can be made out to; <paramref name="Code"/> is ISO 3166-1 alpha-2, the only form
/// Holded accepts.</summary>
internal sealed record Country(string Code, string EnglishName)
{
    /// <summary>Regions .NET knows that ISO never assigned: Diego Garcia, Ceuta and Melilla, the Canary Islands, Kosovo.
    /// The Spanish ones are invoiced as Spain.</summary>
    private static readonly string[] NotIso = ["DG", "EA", "IC", "XK"];

    // Regions such as "419" (Latin America) are numeric.
    private static readonly Dictionary<string, Country> ByCode = CultureInfo.GetCultures(CultureTypes.SpecificCultures)
        .Select(c => new RegionInfo(c.Name))
        .Where(r => r.TwoLetterISORegionName.Length == 2 && !NotIso.Contains(r.TwoLetterISORegionName, StringComparer.Ordinal))
        .DistinctBy(r => r.TwoLetterISORegionName, StringComparer.Ordinal)
        .ToDictionary(r => r.TwoLetterISORegionName, r => new Country(r.TwoLetterISORegionName, r.EnglishName),
            StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<Country> All { get; } =
        [.. ByCode.Values.OrderBy(c => c.EnglishName, StringComparer.InvariantCulture)];

    /// <summary>Null when <paramref name="code"/> is not a country's code.</summary>
    public static Country? Find(string? code) => ByCode.GetValueOrDefault(code?.Trim() ?? string.Empty);
}
