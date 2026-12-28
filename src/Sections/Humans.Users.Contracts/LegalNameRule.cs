using System.Globalization;
using System.Text;

namespace Humans.Users.Contracts;

/// <summary>What a member may enter as a legal first or last name, wherever a form takes one.</summary>
public static class LegalNameRule
{
    /// <summary>The message for a refused name, in the shared resources.</summary>
    public const string TooShortErrorKey = "Validation_NameTooShort";

    /// <summary>
    /// Fewer than two letters, such as an initial. One letter of a script without capitals is enough, because a whole
    /// Chinese surname can be one character. A blank name is not judged here.
    /// </summary>
    public static bool IsTooShort(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;
        // Composed first, so a letter with a separate accent counts once.
        var letters = name.Normalize().EnumerateRunes().Where(Rune.IsLetter).Take(2).ToList();
        return letters.Count < 2
            && !(letters.Count == 1 && Rune.GetUnicodeCategory(letters[0]) == UnicodeCategory.OtherLetter);
    }
}
