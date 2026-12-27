using Microsoft.AspNetCore.Components;

namespace Humans.Base.Helpers;

/// <summary>
/// The version of every library under <c>Humans.Web/wwwroot/lib/&lt;name&gt;/&lt;version&gt;/</c>, written here and nowhere else.
/// Views, stylesheets and scripts leave it out (<c>~/lib/bootstrap/css/bootstrap.min.css</c>): <c>LibUrlTagHelper</c> adds it
/// to <c>&lt;link&gt;</c> and <c>&lt;script&gt;</c> tags, and <see cref="ImportMap"/> adds it to JavaScript imports.
/// </summary>
public static class FrontEndLibraries
{
    private const string Root = "/lib/";

    public static IReadOnlyDictionary<string, string> Versions { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["aspnet-client-validation"] = "0.11.1",
        ["bootstrap"] = "5.3.9",
        ["chart.js"] = "4.6.3",
        ["dompurify"] = "3.5.2",
        ["easymde"] = "2.21.0",
        ["flag-icons"] = "7.9.0",
        ["flatpickr"] = "4.6.13",
        ["font-awesome"] = "7.3.1",
        ["google-fonts"] = "2026-12-11", // the download date
        ["mapbox-gl-draw"] = "1.5.2",
        ["maplibre-gl"] = "6.23.1",
        ["marked"] = "18.4.4",
        ["markerclusterer"] = "2.6.2",
        ["signalr"] = "10.0.11",
        ["tom-select"] = "2.7.0",
        ["turf"] = "7.5.1",
        // 0.2.1 needs @zxing/library 0.23.0, which logs a warning on every frame without a code (zxing-js/library#648).
        ["zxing-browser"] = "0.2.0",
    };

    /// <summary>For <c>&lt;script type="importmap" asp-importmap&gt;</c>: <c>/lib/&lt;name&gt;/</c> to its version folder, for every library.</summary>
    public static ImportMapDefinition ImportMap { get; } = new(
        Versions.SelectMany(v =>
        {
            var folder = $"{Root}{v.Key}/{v.Value}/";
            // The second entry keeps a library's imports of its own files from getting the version twice.
            return new[] { KeyValuePair.Create($"{Root}{v.Key}/", folder), KeyValuePair.Create(folder, folder) };
        }).ToDictionary(StringComparer.Ordinal),
        scopes: null,
        integrity: null);

    /// <summary><c>/lib/bootstrap/css/x.css</c>, with or without a leading <c>~</c>, becomes <c>/lib/bootstrap/5.3.9/css/x.css</c>.</summary>
    /// <exception cref="KeyNotFoundException">The library is not in <see cref="Versions"/>.</exception>
    public static string Url(string path)
    {
        var name = path.IndexOf(Root, StringComparison.Ordinal) + Root.Length;
        var file = path.IndexOf('/', name);
        return $"{path[..file]}/{Versions[path[name..file]]}{path[file..]}";
    }
}
