using System.Globalization;
using System.Text;

namespace Humans.Consent.Services;

/// <summary>Why a legal name deserves a second look. A hint for the reviewer, never a verdict.</summary>
internal enum NameConcern
{
    HoldList,
    Fictional,
    NotAName,
    Unlikely,

    /// <summary>The weekly model check, not a fixed rule: the weakest hint.</summary>
    AiHint,
}

/// <summary><c>Reason</c> is the model's own words, set only for <see cref="NameConcern.AiHint"/>.</summary>
internal sealed record NameMark(NameConcern Concern, string? Reason = null);

internal static class NameConcernExtensions
{
    public static string Label(this NameConcern concern) => concern switch
    {
        NameConcern.HoldList => "Hold list",
        NameConcern.Fictional => "Fictional name",
        NameConcern.NotAName => "Not a name",
        NameConcern.AiHint => "AI hint",
        _ => "Unlikely name",
    };
}

/// <summary>
/// Checks a legal name against the hold list and the fake-name patterns. It leans towards missing a fake over
/// marking a real person, so words that are also real names in some culture (Null, Batman, Niemand) stay out.
/// </summary>
internal sealed class NameScreen(IEnumerable<string> holdNames)
{
    private static readonly string[][] Fictional = ToWords(
    [
        "Daffy Duck", "Donald Duck", "Daisy Duck", "Mickey Mouse", "Minnie Mouse", "Bugs Bunny", "Elmer Fudd",
        "Easter Bunny", "Santa Claus", "Papa Noel", "Father Christmas", "Superman", "Wonder Woman", "Spider Man",
        "Homer Simpson", "Bart Simpson", "Darth Vader", "Luke Skywalker", "Harry Potter", "James Bond",
        "Scooby Doo", "SpongeBob SquarePants", "Pippi Longstocking", "John Doe", "Jane Doe", "Max Mustermann",
        "Erika Mustermann", "Fulano de Tal",
    ]);

    private static readonly HashSet<string> NotNames = new(StringComparer.Ordinal)
    {
        "test", "test test", "testing", "test user", "asdf", "asdfg", "asdfgh", "qwerty", "qwertz", "azerty", "abc", "abcd",
        "xyz", "dummy", "fake", "fake name", "first name", "firstname", "last name", "lastname", "surname", "nombre",
        "apellido", "apellidos", "vorname", "nachname", "user", "username", "n a", "none", "nope", "unknown",
        "anonymous", "anon", "anonimo", "anonima", "anonym", "anonyme", "anoniem", "nobody", "no one", "nadie",
        "no name", "noname", "no thank you", "no thanks", "no gracias", "no gracies", "no grazie", "nein danke",
        "non merci", "nee bedankt", "prefer not to say", "rather not say", "not telling", "private", "privado",
        "privat",
    };

    private readonly string[][] _holdNames = ToWords(holdNames);

    public NameConcern? Check(string? firstName, string? lastName)
    {
        var first = Words(firstName);
        var last = Words(lastName);
        string[] full = [.. first, .. last];

        if (_holdNames.Any(entry => Matches(entry, full)))
            return NameConcern.HoldList;
        if (Fictional.Any(entry => Matches(entry, full)))
            return NameConcern.Fictional;
        if (NotNames.Contains(string.Join(' ', first)) || NotNames.Contains(string.Join(' ', last))
            || NotNames.Contains(string.Join(' ', full)))
            return NameConcern.NotAName;
        if (IsUnlikely(firstName, first) || IsUnlikely(lastName, last)
            || (first.Length > 0 && first.SequenceEqual(last, StringComparer.Ordinal)))
            return NameConcern.Unlikely;
        return null;
    }

    /// <summary>The entry names this person: one word, such as a surname, names nobody in particular.</summary>
    public static bool Identifies(string entry, string? firstName, string? lastName) =>
        Words(entry) is { Length: > 1 } words && Matches(words, [.. Words(firstName), .. Words(lastName)]);

    /// <summary>Every word of the entry is in the name, in any order, or both read the same without spaces.</summary>
    private static bool Matches(string[] entry, string[] name) =>
        entry.Length > 0
        && (entry.All(word => name.Contains(word, StringComparer.Ordinal))
            || string.Equals(string.Concat(entry), string.Concat(name), StringComparison.Ordinal));

    private static bool IsUnlikely(string? raw, string[] words)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var letters = string.Concat(words);
        return letters.Length == 0
            || raw.EnumerateRunes().Any(IsDigitOrSymbol)
            || (letters.Length == 1 && char.IsAsciiLetter(letters[0]))
            || (letters.Length > 2 && letters.All(c => c == letters[0]))
            || words.Any(IsConsonantRun);
    }

    // ModifierSymbol is left out: people type ´ and ` for an apostrophe.
    private static bool IsDigitOrSymbol(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.DecimalDigitNumber or UnicodeCategory.MathSymbol
            or UnicodeCategory.CurrencySymbol or UnicodeCategory.OtherSymbol
        || (rune.IsAscii && "@_#%&*!?/\\".Contains((char)rune.Value, StringComparison.Ordinal));

    // Six, because real Slavic surnames reach five.
    private static bool IsConsonantRun(string word) =>
        word.Length >= 6 && word.All(c => char.IsAsciiLetter(c) && !"aeiouy".Contains(c, StringComparison.Ordinal));

    private static string[][] ToWords(IEnumerable<string> names) => [.. names.Select(Words)];

    /// <summary>Lower-case words without accents or apostrophes, so spelling variants compare equal.</summary>
    private static string[] Words(string? name)
    {
        var folded = new StringBuilder();
        foreach (var c in (name ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || "'’´`".Contains(c, StringComparison.Ordinal))
                continue;
            folded.Append(char.IsPunctuation(c) || char.IsSymbol(c) || char.IsControl(c) ? ' ' : char.ToLowerInvariant(c));
        }
        return folded.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}
