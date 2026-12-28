using AwesomeAssertions;

namespace Humans.Analyzers.Tests;

public class RepositoryContextRuleTests
{
    private const string Stubs = """
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext { }
            public interface IDbContextFactory<TContext> where TContext : DbContext { TContext CreateDbContext(); }
        }

        namespace Humans.Base.Interfaces.Repositories { public interface IRepository { } }

        """;

    private static async Task<int> CountAsync(string type)
    {
        var source = $$"""
            using Humans.Base.Interfaces.Repositories;
            using Microsoft.EntityFrameworkCore;

            {{Stubs}}
            namespace Humans.Sample.Data
            {
                public class SampleDbContext : DbContext { }

                {{type}}
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(new SectionRulesAnalyzer(), "Humans.Sample", source);
        return diagnostics.Count(d => string.Equals(d.Id, "HUM0082", StringComparison.Ordinal));
    }

    [HumansTheory]
    [Xunit.InlineData("public class R(SampleDbContext db) : IRepository { public object D => db; }")]
    [Xunit.InlineData("public class R(DbContext db) : IRepository { public object D => db; }")]
    [Xunit.InlineData("public class R(IDbContextFactory<SampleDbContext> factory, SampleDbContext db) : IRepository { public object D => db; }")]
    [Xunit.InlineData("public class R(IDbContextFactory<SampleDbContext> factory) : IRepository { private readonly SampleDbContext _db = factory.CreateDbContext(); }")]
    [Xunit.InlineData("public class R : IRepository { public SampleDbContext Db { get; set; } }")]
    public async Task Repository_HoldsContext_IsReportedOnce(string type) =>
        (await CountAsync(type)).Should().Be(1);

    [HumansTheory]
    [Xunit.InlineData("public class R(IDbContextFactory<SampleDbContext> factory) : IRepository { public object D() => factory.CreateDbContext(); }")]
    [Xunit.InlineData("public class R : IRepository { private static object Query(SampleDbContext db) => db; }")]
    public async Task Repository_OpensContextPerCall_IsClean(string type) =>
        (await CountAsync(type)).Should().Be(0);

    [HumansFact]
    public async Task OtherClass_HoldsContext_IsLeftToOtherRules() =>
        (await CountAsync("public class Store(SampleDbContext db) { public object D => db; }")).Should().Be(0);
}
