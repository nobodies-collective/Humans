using System.Text.RegularExpressions;
using AwesomeAssertions;
using Humans.Guide.Services;

namespace Humans.Guide.Tests.Services;

/// <summary>
/// The leak check, run over every file that actually ships: an anonymous reader never receives a
/// role heading written for somebody else.
/// </summary>
public class GuideShippedContentFilterTests
{
    private static readonly Regex PrivilegedHeading = new(
        @"^##\s+As\s+an?\s+(?:\[)?(?:Coordinator|Board)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    [HumansFact]
    public void Apply_Anonymous_SeesNoRestrictedHeading()
    {
        var leaks = new List<string>();
        var restricted = 0;

        foreach (var file in Directory.GetFiles(GuideDir(), "*.md"))
        {
            var markdown = File.ReadAllText(file);
            restricted += markdown.Split('\n').Count(l => PrivilegedHeading.IsMatch(l));
            var document = GuideTestRoles.Segmenter.Segment(markdown);
            var visible = GuideFilter.Apply(document, GuideRoleContext.Anonymous);

            foreach (var line in visible.Split('\n').Select(l => l.TrimEnd('\r')))
            {
                if (PrivilegedHeading.IsMatch(line))
                {
                    leaks.Add($"{Path.GetFileName(file)}: {line}");
                }
            }
        }

        restricted.Should().BePositive("the guide has Coordinator and Board headings; finding none means their format changed");
        leaks.Should().BeEmpty(
            "a Coordinator or Board/Admin heading reaching an anonymous reader means its block "
            + "was served to everyone");
    }

    [HumansFact]
    public void Apply_Admin_ReceivesEveryFileWhole()
    {
        var context = new GuideRoleContext(
            IsTeamCoordinator: false,
            IsCampLead: false,
            SystemRoles: new HashSet<string>([Base.Constants.RoleNames.Admin], StringComparer.Ordinal));

        var files = Directory.GetFiles(GuideDir(), "*.md");
        files.Should().NotBeEmpty("the guide ships from docs/guide; finding no page means it moved");

        foreach (var file in files)
        {
            var markdown = File.ReadAllText(file);

            GuideFilter.Apply(GuideTestRoles.Segmenter.Segment(markdown), context)
                .Should().Be(markdown, because: $"{Path.GetFileName(file)} must reach an admin intact");
        }
    }

    private static string GuideDir() => Path.Combine(LocateRepoRoot(), "docs", "guide");

    private static string LocateRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Humans.slnx")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException(
            "Could not locate repository root (no Humans.slnx above " + AppContext.BaseDirectory + ").");
    }
}
