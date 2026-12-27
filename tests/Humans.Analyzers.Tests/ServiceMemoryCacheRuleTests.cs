using AwesomeAssertions;

namespace Humans.Analyzers.Tests;

public class ServiceMemoryCacheRuleTests
{
    private const string Stubs = """
        namespace Microsoft.Extensions.Caching.Memory
        {
            public interface IMemoryCache { }
            public class MemoryCache : IMemoryCache { }
        }

        namespace Humans.Base.Interfaces
        {
            public interface IApplicationService { }
            public interface IOrchestrator { }
            public interface ISection { }
        }

        """;

    private static async Task<int> CountAsync(string type, string ns = "Humans.Sample.Services", bool inSection = true)
    {
        var entryPoint = inSection ? "namespace Humans.Sample { public class Section : Humans.Base.Interfaces.ISection { } }" : "";
        var source = $$"""
            using Humans.Base.Interfaces;
            using Microsoft.Extensions.Caching.Memory;

            {{Stubs}}
            {{entryPoint}}
            namespace {{ns}}
            {
                public interface ISampleService : IApplicationService { }

                {{type}}
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(new SectionRulesAnalyzer(), "Humans.Sample", source);
        return diagnostics.Count(d => string.Equals(d.Id, "HUM0077", StringComparison.Ordinal));
    }

    [HumansTheory]
    [Xunit.InlineData("public class S(IMemoryCache cache) : ISampleService { public object C => cache; }")]
    [Xunit.InlineData("public class S(IMemoryCache cache) : IOrchestrator { public object C => cache; }")]
    [Xunit.InlineData("public class S(MemoryCache cache) : ISampleService { public object C => cache; }")]
    [Xunit.InlineData("public class S : ISampleService { public S(int a) { } public S(IMemoryCache cache) { } }")]
    [Xunit.InlineData("public class S : ISampleService { private readonly IMemoryCache _cache = null!; public object C => _cache; }")]
    public async Task Service_HoldsMemoryCache_IsReportedOnce(string type) =>
        (await CountAsync(type)).Should().Be(1);

    [HumansFact]
    public async Task Service_InNestedNamespace_IsReported() =>
        (await CountAsync("public class S(IMemoryCache cache) : ISampleService { public object C => cache; }", "Humans.Sample.Services.Stores"))
            .Should().Be(1);

    [HumansFact]
    public async Task UnmarkedClass_BesideServices_IsReported() =>
        (await CountAsync("public class Helper(IMemoryCache cache) { public object C => cache; }")).Should().Be(1);

    [HumansFact]
    public async Task UnmarkedClass_OutsideSections_IsClean() =>
        (await CountAsync("public class Throttle(IMemoryCache cache) { public object C => cache; }", inSection: false))
            .Should().Be(0);

    [HumansFact]
    public async Task UnmarkedClass_InStores_IsClean() =>
        (await CountAsync("public class Throttle(IMemoryCache cache) { public object C => cache; }", "Humans.Sample.Services.Stores"))
            .Should().Be(0);

    [HumansFact]
    public async Task Service_WithoutMemoryCache_IsClean() =>
        (await CountAsync("public class S : ISampleService { }")).Should().Be(0);

    [HumansFact]
    public async Task ReviewedException_HoldsMemoryCache_IsClean() =>
        (await CountAsync("public class GuideContentService(IMemoryCache cache) : ISampleService { public object C => cache; }", "Humans.Guide.Services"))
            .Should().Be(0);
}
