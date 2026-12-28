using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Humans.Base.Helpers;

public static partial class SlugHelper
{
    private static readonly HashSet<string> ReservedCampSlugs = new(StringComparer.OrdinalIgnoreCase)
    {
        "register", "admin",
    };

    public static string GenerateSlug(string name)
    {
        var slug = NonAlphanumericRegex().Replace(ToPlainLetters(name.ToLowerInvariant()), "-");
        return slug.Trim('-');
    }

    /// <summary>"é" becomes "e". The letters Unicode does not split into a base and an accent are spelled out.</summary>
    private static string ToPlainLetters(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            _ = c switch
            {
                'ß' => plain.Append("ss"),
                'æ' => plain.Append("ae"),
                'œ' => plain.Append("oe"),
                'ø' => plain.Append('o'),
                'ł' => plain.Append('l'),
                _ => plain.Append(c),
            };
        }

        return plain.ToString();
    }

    public static bool IsReservedCampSlug(string slug)
    {
        return ReservedCampSlugs.Contains(slug);
    }

    /// <summary>
    /// Returns true when <paramref name="slug"/> is a well-formed kebab-case slug:
    /// lowercase ASCII letters / digits / hyphens, starts and ends with an
    /// alphanumeric, no consecutive hyphens, length 1..maxLength.
    /// </summary>
    public static bool IsValidKebabSlug(string? slug, int maxLength = 60)
    {
        if (string.IsNullOrEmpty(slug) || slug.Length > maxLength) return false;
        return KebabSlugRegex().IsMatch(slug);
    }

    [GeneratedRegex(@"[^a-z0-9]+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NonAlphanumericRegex();

    [GeneratedRegex(@"^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex KebabSlugRegex();
}
