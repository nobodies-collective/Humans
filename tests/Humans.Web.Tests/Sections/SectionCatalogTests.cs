using System.Reflection;
using AwesomeAssertions;
using Humans.Agent.Contracts;
using Humans.Base.Interfaces;
using Humans.Web.Extensions;
using Xunit;

namespace Humans.Web.Tests.Sections;

/// <summary>
/// The startup section list describes what the app composes, and a contributed fact naming no section surfaces
/// instead of vanishing.
/// </summary>
public class SectionCatalogTests
{
    private sealed class Annotator(params SectionAnnotation[] annotations) : ISectionAnnotations
    {
        public IEnumerable<SectionAnnotation> Annotations() => annotations;
    }

    private static IReadOnlyList<(string Name, Assembly Assembly, ISection Section)> Shipped() =>
        SectionDiscoveryExtensions.ShippedSections();

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> NoneUnmet =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    private static ISectionCatalog Build(params ISectionAnnotations[] annotators) =>
        SectionCatalogBuilder.Build(Shipped(), annotators, NoneUnmet);

    [HumansFact]
    public void Build_ShippedSections_DescribesEach()
    {
        var catalog = Build();

        catalog.Sections.Should().HaveCount(Shipped().Count);
        catalog.Sections.Select(s => s.Name).Should().Contain(["Issues", "Guide", "Agent", "Debug"]);
    }

    [HumansFact]
    public void Build_TableOwningSection_ListsItsDbContext()
    {
        Build().Sections.Single(s => string.Equals(s.Name, "Issues", StringComparison.Ordinal))
            .DbContexts.Should().Contain("IssuesDbContext");
    }

    [HumansFact]
    public void Build_SectionFacts_ComeFromTheAssembly()
    {
        var issues = Build().Sections.Single(s => string.Equals(s.Name, "Issues", StringComparison.Ordinal));

        issues.HasContracts.Should().BeTrue();
        issues.ServiceInterfaces.Should().Contain("IIssuesService");
        issues.Repositories.Should().Contain("IIssuesRepository");
        issues.DependsOn.Should().Contain("Auth");

        // The issue-queue seam sits on the sections that own a queue, not on Issues.
        Build().Sections.Single(s => string.Equals(s.Name, "Tickets", StringComparison.Ordinal))
            .Seams.Should().Contain(["IIssueQueueOwner", "ISectionAnnotations"]);
    }

    [HumansFact]
    public void Build_ResourceTypes_MatchTheParityTests()
    {
        // /Development/Translations reads its set list from the catalog; it must not drift from the parity tests' list.
        Build().Sections.Where(s => s.IsActive && s.ResourceType is not null).Select(s => s.ResourceType)
            .Should().BeEquivalentTo(SectionDiscoveryExtensions.SectionResourceTypes());
    }

    [HumansFact]
    public void Build_AnnotationCasingDiffers_StillMatchesSection()
    {
        var catalog = Build(new Annotator(new SectionAnnotation("iSsUeS", "Guide page", "/Guide/Issues")));

        catalog.Sections.Single(s => string.Equals(s.Name, "Issues", StringComparison.Ordinal)).Annotations
            .Should().ContainSingle(a => string.Equals(a.Facet, "Guide page", StringComparison.Ordinal));
        catalog.UnmatchedAnnotations.Should().BeEmpty();
    }

    [HumansFact]
    public void Build_AnnotationForUnknownSection_IsListedUnmatched()
    {
        var catalog = Build(new Annotator(
            new SectionAnnotation("Profiles", "Issue queue", "UsersAdmin"),
            new SectionAnnotation("Issues", "Issue queue", "Admin")));

        catalog.UnmatchedAnnotations.Should().ContainSingle()
            .Which.Section.Should().Be("Profiles");
        catalog.Sections.SelectMany(s => s.Annotations).Should().ContainSingle();
    }

    [HumansFact]
    public void TryResolve_AnyCasing_ReturnsCanonicalName()
    {
        var catalog = Build();

        catalog.TryResolve("issues", out var canonical).Should().BeTrue();
        canonical.Should().Be("Issues");

        catalog.TryResolve("  Issues  ", out _).Should().BeTrue();
    }

    [HumansTheory]
    [InlineData("NotASection")]
    [InlineData(null)]
    [InlineData("   ")]
    public void TryResolve_NotASection_Fails(string? name) =>
        Build().TryResolve(name, out _).Should().BeFalse();

    [HumansFact]
    public void AgentDocKeys_EachNameARealSection()
    {
        // The agent's keys are a subset (operator-only sections are off it), but a key naming no section dead-ends
        // the tool and the model answers from the FAQ instead.
        var catalog = Build();

        AgentSectionKeys.All.Where(key => !catalog.TryResolve(key, out _))
            .Should().BeEmpty("every agent doc key must name a discovered section");
    }

    [HumansFact]
    public void Build_RealAnnotators_AreDiscovered()
    {
        var annotators = SectionDiscoveryExtensions.DiscoverImplementations<ISectionAnnotations>();

        annotators.Select(a => a.GetType().Assembly.GetName().Name)
            .Should().Contain(["Humans.Agent", "Humans.Guide", "Humans.Tickets"]);

        SectionCatalogBuilder.Build(Shipped(), annotators, NoneUnmet)
            .Sections.SelectMany(s => s.Annotations)
            .Select(a => a.Facet).Distinct(StringComparer.Ordinal)
            .Should().Contain(["Agent doc key", "Guide page", "Issue queue"]);
    }

    [HumansFact]
    public void Build_UnmetDependency_ShowsOnNamedSection()
    {
        var target = Shipped()[0].Name;
        var unmet = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [target] = ["Web"],
        };

        var sections = SectionCatalogBuilder.Build(Shipped(), [], unmet).Sections;

        sections.Single(s => string.Equals(s.Name, target, StringComparison.Ordinal)).ConsumedWhileInactiveBy.Should().Equal("Web");
        sections.Where(s => !string.Equals(s.Name, target, StringComparison.Ordinal)).Should().OnlyContain(s => s.ConsumedWhileInactiveBy.Count == 0);
    }
}
