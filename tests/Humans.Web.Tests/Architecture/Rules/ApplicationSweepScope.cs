using AwesomeAssertions;

namespace Humans.Web.Tests.Architecture.Rules;

/// <summary>
/// The one set of service classes the generic service rules sweep: every concrete class in a section's
/// <c>.Services</c> namespace. A per-rule anchor drifted silently as types moved, keeping the rules green while they
/// covered less.
/// </summary>
internal static class ApplicationSweepScope
{
    public static IReadOnlyList<Type> ServiceTypes()
    {
        List<Type> types =
        [
            .. Extensions.SectionDiscoveryExtensions.SectionAssemblies()
                .SelectMany(a => a.GetTypes())
                .Where(t => t.IsClass && !t.IsAbstract)
                .Where(t => t.Namespace?.StartsWith("Humans.", StringComparison.Ordinal) == true
                         && t.Namespace.EndsWith(".Services", StringComparison.Ordinal)),
        ];
        types.Should().HaveCountGreaterThan(100,
            "the sweep is anchored on the *.Services namespaces; this few means the services moved out from under it");
        return types;
    }
}
