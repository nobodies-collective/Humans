using System.Globalization;
using Microsoft.Extensions.Localization;

namespace Humans.Integration.Tests.Localization;

/// <summary>
/// Wraps every localized lookup in <see cref="PseudoStringLocalizer.Open"/>/<see cref="PseudoStringLocalizer.Close"/>,
/// so any unbracketed prose in rendered HTML is a hard-coded literal. Also reaches <c>IViewLocalizer</c> and
/// <c>IHtmlLocalizer&lt;T&gt;</c>.
/// </summary>
internal sealed class PseudoStringLocalizerFactory : IStringLocalizerFactory
{
    public IStringLocalizer Create(Type resourceSource) => PseudoStringLocalizer.Instance;

    public IStringLocalizer Create(string baseName, string location) => PseudoStringLocalizer.Instance;
}

/// <summary>
/// Returns the key itself, bracketed: the sweep only checks for markers, so this stays independent of which .resx
/// entries exist. Format arguments follow the key inside the brackets, so a link a message carries still arrives.
/// </summary>
internal sealed class PseudoStringLocalizer : IStringLocalizer
{
    /// <summary>U+27E6, which never occurs in app content.</summary>
    public const char Open = '⟦';

    public const char Close = '⟧';

    public static readonly PseudoStringLocalizer Instance = new();

    public LocalizedString this[string name] => Mark(name, name);

    public LocalizedString this[string name, params object[] arguments] =>
        Mark(name, arguments is { Length: > 0 }
            ? $"{name}({string.Join(", ", arguments.Select(a => Convert.ToString(a, CultureInfo.CurrentCulture)))})"
            : name);

    // The sweep never enumerates resources; it only inspects rendered output for markers.
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];

    private static LocalizedString Mark(string name, string value) =>
        new(name, $"{Open}{value}{Close}", resourceNotFound: false);
}
