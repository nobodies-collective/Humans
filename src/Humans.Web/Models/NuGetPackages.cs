using System.Xml.Linq;

namespace Humans.Web.Models;

/// <summary><c>Directory.Packages.props</c>, embedded in this assembly, so the About page shows the versions the build used.</summary>
public static class NuGetPackages
{
    public static IReadOnlyDictionary<string, string> Versions { get; } = Load();

    private static Dictionary<string, string> Load()
    {
        using var stream = typeof(NuGetPackages).Assembly.GetManifestResourceStream("Directory.Packages.props")
                           ?? throw new InvalidOperationException("Directory.Packages.props is not embedded in Humans.Web.");
        return XDocument.Load(stream).Descendants("PackageVersion")
            .ToDictionary(p => p.Attribute("Include")!.Value, p => p.Attribute("Version")!.Value, StringComparer.Ordinal);
    }
}
