using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Base.Helpers;
using Humans.Web.Models;

namespace Humans.Web.Tests.Views;

/// <summary>The About page looks each version up by name, so a name missing from the lists would break the page.</summary>
public partial class AboutPageVersionTests
{
    [GeneratedRegex("""About_Cat_\w+"\]\.Value, "(?<name>[^"]+)"|FrontEndLibraries\.Versions\["(?<library>[^"]+)"\]""", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Lookup();

    [HumansFact]
    public void AboutPage_Name_IsListed()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir.FullName, "Humans.slnx")))
            dir = dir.Parent!;
        var lookups = Lookup().Matches(File.ReadAllText(Path.Combine(dir.FullName, "src/Humans.Web/Views/About/Index.cshtml")));

        lookups.Select(m => m.Groups["name"].Value).Where(n => n.Length > 0)
            .Should().NotBeEmpty().And.BeSubsetOf(NuGetPackages.Versions.Keys);
        lookups.Select(m => m.Groups["library"].Value).Where(n => n.Length > 0)
            .Should().BeEquivalentTo(FrontEndLibraries.Versions.Keys.Except(["google-fonts"], StringComparer.Ordinal));
    }
}
