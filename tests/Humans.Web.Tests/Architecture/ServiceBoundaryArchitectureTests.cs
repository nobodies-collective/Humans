using Microsoft.Extensions.DependencyModel;
using System.Reflection;
using AwesomeAssertions;
using Humans.Base.Interfaces;
using Humans.Base.Interfaces.Repositories;

namespace Humans.Web.Tests.Architecture;

public class ServiceBoundaryArchitectureTests
{
    [HumansFact]
    public void BoundaryInterfaces_Each_IsMarkedApplicationService()
    {
        var boundaries = ApplicationInterfaceTypes().Where(IsApplicationServiceBoundaryName).ToList();
        boundaries.Should().NotBeEmpty("the sweep must find the service interfaces it checks");

        var unmarked = boundaries
            .Where(t => t != typeof(IApplicationService) && t != typeof(IOrchestrator))
            .Where(t => !typeof(IApplicationService).IsAssignableFrom(t))
            .Where(t => !typeof(IOrchestrator).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .Order(StringComparer.Ordinal)
            .ToList();

        unmarked.Should().BeEmpty(
            because: "I*Service, I*Query, and I*Calculator interfaces are application service boundaries and must be searchable/reforge-addressable via IApplicationService or IOrchestrator");
    }

    [HumansFact]
    public void RepositoryInterfaces_Each_IsMarkedRepository()
    {
        var repositories = ApplicationInterfaceTypes()
            .Where(t => t.Name.EndsWith("Repository", StringComparison.Ordinal))
            .Where(t => t != typeof(IRepository))
            .ToList();
        repositories.Should().NotBeEmpty("the sweep must find the repository interfaces it checks");

        var unmarked = repositories
            .Where(t => !typeof(IRepository).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .Order(StringComparer.Ordinal)
            .ToList();

        unmarked.Should().BeEmpty(
            because: "I*Repository interfaces are persistence boundaries and must be searchable/reforge-addressable via IRepository");
    }

    // Contracts leaves are scanned too: they carry neither the section namespace nor [Section], and a service
    // interface living entirely on a leaf would otherwise leave the sweep. Base is scanned for the Users core it holds.
    private static IEnumerable<Type> ApplicationInterfaceTypes() =>
        SectionAssemblies()
            .Concat(SectionContractsAssemblies())
            .Append(typeof(IApplicationService).Assembly)
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsInterface);

    private static IEnumerable<Assembly> SectionAssemblies() =>
        Extensions.SectionDiscoveryExtensions.SectionAssemblies();

    /// <summary>Found by name: a leaf carries no <c>[Section]</c> marker because it registers nothing.</summary>
    private static IEnumerable<Assembly> SectionContractsAssemblies() =>
        DependencyContext.Default?.RuntimeLibraries
            .Where(l => l.Name.StartsWith("Humans.", StringComparison.Ordinal)
                        && l.Name.EndsWith(".Contracts", StringComparison.Ordinal))
            .Select(l =>
            {
                try
                {
                    return Assembly.Load(new AssemblyName(l.Name));
                }
                catch (Exception ex) when (ex is FileNotFoundException or BadImageFormatException)
                {
                    return null;
                }
            })
            .OfType<Assembly>()
        ?? [];

    private static bool IsApplicationServiceBoundaryName(Type type) =>
        type.Name.EndsWith("Service", StringComparison.Ordinal) ||
        type.Name.EndsWith("Query", StringComparison.Ordinal) ||
        type.Name.EndsWith("Calculator", StringComparison.Ordinal);
}
