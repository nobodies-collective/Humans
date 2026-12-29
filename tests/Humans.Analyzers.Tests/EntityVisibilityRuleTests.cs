using AwesomeAssertions;

namespace Humans.Analyzers.Tests;

public class EntityVisibilityRuleTests
{
    private static async Task<int> CountAsync(string types, string assembly = "Humans.Sample")
    {
        var source = $$"""
            using Microsoft.EntityFrameworkCore;

            namespace Microsoft.EntityFrameworkCore
            {
                public class DbContext { }
                public class DbSet<TEntity> where TEntity : class { }
            }

            namespace Humans.Sample
            {
                {{types}}
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(new SectionRulesAnalyzer(), assembly, source);
        return diagnostics.Count(d => string.Equals(d.Id, "HUM0081", StringComparison.Ordinal));
    }

    [HumansTheory]
    [Xunit.InlineData("public class Camp { }")]
    [Xunit.InlineData("public record Camp;")]
    public async Task Entity_Public_IsReported(string entity) =>
        (await CountAsync(entity + " internal class SampleDbContext : DbContext { public DbSet<Camp> Camps { get; } }"))
            .Should().Be(1);

    [HumansTheory]
    [Xunit.InlineData("internal class Camp { }", "Camp")]
    [Xunit.InlineData("internal class Outer { public class Camp { } }", "Outer.Camp")]
    public async Task Entity_Internal_IsClean(string entity, string name) =>
        (await CountAsync($"{entity} internal class SampleDbContext : DbContext {{ public DbSet<{name}> Camps {{ get; }} }}"))
            .Should().Be(0);

    [HumansFact]
    public async Task PublicClass_NotInAContext_IsClean() =>
        (await CountAsync("public class Camp { } public class Holder { public DbSet<Camp> Camps { get; } }")).Should().Be(0);

    [HumansTheory]
    [Xunit.InlineData("Humans.Base")]
    [Xunit.InlineData("Framework")]
    public async Task Entity_OutsideTheSections_IsClean(string assembly) =>
        (await CountAsync("public class Key { } public class KeysDbContext : DbContext { public DbSet<Key> Keys { get; } }", assembly))
            .Should().Be(0);
}
