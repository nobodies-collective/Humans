using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Humans.Base.Extensions;
using Humans.Base.Helpers;
using Humans.DemoData.Host;
using Humans.DemoData.Legal;
using Humans.DemoData.Surveys;
using NodaTime;
using Npgsql;

namespace Humans.Integration.Tests.Localization;

/// <summary>
/// Unbracketed text on a public page that is not a missing translation: data, names, and content that is English or
/// untranslated on purpose.
/// </summary>
internal sealed partial class SweepAllowList
{
    /// <summary>Pages that are English by decision (Tour.md; localization-admin-exempt for the logo library).</summary>
    private static readonly HashSet<string> EnglishOnlyUrls = new(StringComparer.OrdinalIgnoreCase)
    {
        "/Tour", "/About/Logos",
    };

    /// <summary>Parts of a page that are not ours to translate.</summary>
    private static readonly Dictionary<string, string> SkippedElements = new(StringComparer.OrdinalIgnoreCase)
    {
        // Package, licence, ingredient and contributor names.
        ["/About"] = "table, ul.mb-0.small > li, .col-md-4 > h5, a[href^='https://github.com/']",
        ["/Account/Login"] = ".card.border-warning", // dev login, never in Production
        ["/Guide/GettingStarted"] = ".guide-content",
        ["/Guide"] = ".guide-content", // the handbook is English-only (Guide.md)
        ["/Home"] = "a[href='/Tour']", // the Tour card is English, like /Tour
    };

    /// <summary>
    /// The section "?" help dialog on every page: its title, guide, glossary and access table are English by decision
    /// (localization-admin-exempt, peterdrier/Humans#1576), like the Guide handbook. Its tab names stay checked.
    /// </summary>
    private const string HelpDialogContent = "[id^='sectionHelp-'] .modal-title, [id^='sectionHelp-'] .tab-content";

    /// <summary>
    /// Brands, licence names, markdown and recurrence-rule samples, and the tier names that are the same legal term in
    /// every language.
    /// </summary>
    private static readonly HashSet<string> Names = new(StringComparer.Ordinal)
    {
        "(AGPL-3.0).", "Alice", "Bob", "FREQ=WEEKLY;BYDAY=TU", "GNU Affero General Public License v3.0",
        "Anthropic (Claude)", "Asociado", "Colaborador", "Gmail (Google Workspace)", "Google Maps", "Google OAuth",
        "Google Workspace", "Holded", "Instagram", "MailerLite", "Nobodies Collective", "Stripe", "Ticket Tailor",
    };

    private static readonly string[] LanguageCodes = ["en", "es", "de", "fr", "it", "pt", "ca", "nl"];

    // Culture-formatted dates come out in English under the sweep's culture.
    private static readonly HashSet<string> DateWords = new(
        new[] { CultureInfo.GetCultureInfo("en").DateTimeFormat }
            .SelectMany(f => f.DayNames.Concat(f.AbbreviatedDayNames).Concat(f.MonthNames).Concat(f.AbbreviatedMonthNames))
            .Where(n => n.Length > 0),
        StringComparer.Ordinal);

    private readonly HashSet<string> _values;

    private SweepAllowList(HashSet<string> storedValues)
    {
        _values = storedValues;
        _values.UnionWith(Names);
        _values.UnionWith(DateTimeZoneProviders.Tzdb.Ids);
        _values.UnionWith(LanguageCodes.Select(c => c.ToDisplayLanguageName()));
        _values.UnionWith(LanguageCodes.Select(c => c.ToUpperInvariant()));
        // Translated, but not by the localizer that marks its words.
        _values.UnionWith(LanguageCatalog.Languages.Keys.Select(c => $"{LanguageCatalog.GetDisplayName(c)} ({c})"));
    }

    /// <summary>
    /// Everything stored as text counts as data: names, and what the story's people wrote in seven languages, whole and as
    /// the pieces a page breaks it into. So does what the demo's vendors have in their books. Not the audit trail: the app
    /// writes that itself, in English.
    /// </summary>
    public static async Task<SweepAllowList> LoadAsync(string connectionString, DemoFiles files, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);

        var columns = new List<(string Schema, string Table, string Column, bool IsText)>();
        await using (var command = new NpgsqlCommand(
            "SELECT table_schema, table_name, column_name, data_type IN ('text', 'character varying') FROM information_schema.columns "
            + "WHERE data_type IN ('text', 'character varying', 'jsonb', 'ARRAY') "
            + "AND table_schema NOT IN ('pg_catalog', 'information_schema') AND table_name NOT LIKE 'audit_log%'",
            connection))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                columns.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetBoolean(3)));
        }

        // The assistant's opinion is asked for again every time, and never stored; the statutes stay where they are published.
        var written = new HashSet<string>(JsonTexts(SurveyPlans.Opinion), StringComparer.Ordinal)
        {
            LegalTexts.Statutes.Es, LegalTexts.Statutes.En, LegalTexts.Statutes.De,
        };
        foreach (var books in Directory.EnumerateFiles(files.ContentRootPath, "*.json"))
            written.UnionWith(JsonTexts(await File.ReadAllTextAsync(books, ct)));
        foreach (var (schema, table, column, isText) in columns)
        {
            // Identifiers come from information_schema, quoted.
            var value = isText ? $"\"{column}\"" : $"to_jsonb(\"{column}\")::text";
            await using var command = new NpgsqlCommand(
                $"SELECT DISTINCT {value} FROM \"{schema}\".\"{table}\" WHERE \"{column}\" IS NOT NULL",
                connection);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                written.UnionWith(isText ? [reader.GetString(0)] : JsonTexts(reader.GetString(0)));
        }

        return new SweepAllowList([.. written.SelectMany(text => RenderedTextScanner.ExtractTextRuns(SanitizedMarkdownRenderer.Render(text))
            .Append(RenderedTextScanner.CollapseWhitespace(text)))]);
    }

    private static IEnumerable<string> JsonTexts(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. TextsIn(document.RootElement)];
    }

    private static IEnumerable<string> TextsIn(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => [element.GetString()!],
        JsonValueKind.Array => element.EnumerateArray().SelectMany(TextsIn),
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => TextsIn(p.Value)),
        _ => [],
    };

    public static bool IsEnglishOnly(string url) => EnglishOnlyUrls.Contains(url);

    public static string SkippedElementsFor(string url) =>
        SkippedElements.TryGetValue(url, out var page) ? $"{HelpDialogContent}, {page}" : HelpDialogContent;

    public bool Allows(string run) => IsDataTogether(run.Trim().TrimEnd(':'));

    /// <summary>A page puts data together: "1. Motion", "· Hall 3", "Kitchen — December 2026", "(someone@example.org)".</summary>
    private bool IsDataTogether(string text) => text.Length == 0
        || IsData(text)
        || Joints().Matches(text).Any(joint => (joint.Index == 0 || IsData(text[..joint.Index].TrimEnd()))
            && IsDataTogether(text[(joint.Index + joint.Length)..].TrimStart()));

    private bool IsData(string text)
    {
        if (text.Count(char.IsLetter) <= 1 // a number, or an avatar initial
            || Address().IsMatch(text)
            || IsDate(text)
            || _values.Contains(text)
            || IsCutShort(text))
            return true;

        // A first name followed by a last name.
        var parts = text.Split(' ');
        return parts.Length == 2 && parts.All(_values.Contains);
    }

    private bool IsCutShort(string text)
    {
        var start = text.TrimEnd('.', '…');
        return start.Length < text.Length && start.Length >= 20 && _values.Any(v => v.StartsWith(start, StringComparison.Ordinal));
    }

    private static bool IsDate(string text)
    {
        var words = text.Split([' ', ',', '.', ':'], StringSplitOptions.RemoveEmptyEntries);
        return words.Any(DateWords.Contains) && words.All(w => DateWords.Contains(w) || w.All(char.IsDigit));
    }

    // Between two pieces, or before the first: a list's comma, a symbol, a number, a bracket.
    [GeneratedRegex(@"[,:]\s|\s[·—–›/@-](\s|$)|[()–]|^([^\p{L}\p{N}\s]+|\d+\.)\s", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Joints();

    [GeneratedRegex(@"^(\S+@\S+\.\S+|@\S+|https?://\S*|[a-z0-9-]+(\.[a-z0-9-]+)+(/\S*)?|[0-9a-f]{8}…)$", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Address();
}
