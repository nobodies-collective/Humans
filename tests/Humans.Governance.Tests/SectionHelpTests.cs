using Humans.Base.Interfaces;
using AwesomeAssertions;
using Humans.Base.Models;

namespace Humans.Governance.Tests;

/// <summary>
/// Docs/help/ ships as an embedded resource: a renamed file or missing csproj entry shows as a null Guide or Glossary.
/// </summary>
public class SectionHelpTests
{
    private static SectionHelpEntry Entry(string key) =>
        ((ISectionHelp)new Section()).HelpEntries.Single(e => string.Equals(e.Key, key, StringComparison.Ordinal));

    [HumansFact]
    public void Help_Entries_AreInCorpusOrder()
    {
        ((ISectionHelp)new Section()).HelpEntries
            .Select(e => (e.Key, e.Order))
            .Should().Equal(("Governance", 60));
    }

    [HumansFact]
    public void Help_ReadsGovernanceFromAssembly()
    {
        var entry = Entry("Governance");

        entry.Guide.Should().StartWith("## Governance & Tiers");
        entry.Guide.Should().EndWith("- Terms end on 31 December of an odd year; apply again to continue", "the file's trailing newline is framing, not content");
        entry.Glossary.Should().StartWith("## Governance Glossary");
        entry.Glossary.Should().Contain("| **Human** | A member of Nobodies Collective. We say \"humans\", not \"members\" or \"volunteers\". |");
    }
}
