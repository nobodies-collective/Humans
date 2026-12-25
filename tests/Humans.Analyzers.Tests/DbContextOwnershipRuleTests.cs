using AwesomeAssertions;
using Microsoft.CodeAnalysis;

namespace Humans.Analyzers.Tests;

public class DbContextOwnershipRuleTests
{
    private const string Stubs = """
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext { }
        }

        namespace Humans.Infrastructure.Data
        {
            public class UsersDbContext : Microsoft.EntityFrameworkCore.DbContext { }
            public class SystemSettingsDbContext : Microsoft.EntityFrameworkCore.DbContext { }
        }

        namespace Humans.Base.Interfaces.Repositories
        {
            public interface IRepository { }
            public interface IUserRepository : IRepository { }
        }

        namespace Microsoft.EntityFrameworkCore.Design
        {
            public interface IDesignTimeDbContextFactory<TContext>
            {
                TContext CreateDbContext(string[] args);
            }
        }

        namespace Microsoft.Extensions.Hosting
        {
            public interface IHostedLifecycleService { }
        }
        """;

    private static bool IsHum0009(Diagnostic d) =>
        string.Equals(d.Id, "HUM0009", StringComparison.Ordinal);

    [HumansFact]
    public async Task Analyze_NonRepositoryUsersDbContext_Fires()
    {
        var source = Stubs + """

            namespace Humans.Infrastructure.Jobs
            {
                public sealed class SomeJob
                {
                    public SomeJob(Humans.Infrastructure.Data.UsersDbContext dbContext)
                    {
                    }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        var hits = diagnostics.Where(IsHum0009).ToList();
        hits.Should().ContainSingle();
        hits[0].Severity.Should().Be(DiagnosticSeverity.Error);
    }

    [HumansFact]
    public async Task Analyze_NonRepositorySectionDbContext_Fires()
    {
        var source = Stubs + """

            namespace Humans.Infrastructure.Jobs
            {
                public sealed class SomeJob
                {
                    public SomeJob(Humans.Infrastructure.Data.SystemSettingsDbContext dbContext)
                    {
                    }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        var hits = diagnostics.Where(IsHum0009).ToList();
        hits.Should().ContainSingle();
        hits[0].Severity.Should().Be(DiagnosticSeverity.Error);
    }

    [HumansFact]
    public async Task Analyze_Repository_IsSilent()
    {
        var source = Stubs + """

            namespace Humans.Infrastructure.Repositories.Users
            {
                public sealed class UserRepository : Humans.Base.Interfaces.Repositories.IUserRepository
                {
                    public UserRepository(Humans.Infrastructure.Data.UsersDbContext dbContext)
                    {
                    }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        diagnostics.Where(IsHum0009).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Analyze_DesignTimeFactory_IsSilent()
    {
        var source = Stubs + """

            namespace Humans.Infrastructure.Data
            {
                public sealed class UsersDbContextFactory :
                    Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<Humans.Infrastructure.Data.UsersDbContext>
                {
                    public Humans.Infrastructure.Data.UsersDbContext CreateDbContext(string[] args) => new();
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        diagnostics.Where(IsHum0009).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Analyze_HostingLifecycleService_IsSilent()
    {
        var source = Stubs + """

            namespace Humans.Base.Hosting
            {
                public sealed class DatabaseMigrationHostedService :
                    Microsoft.Extensions.Hosting.IHostedLifecycleService
                {
                    public void Run(Humans.Infrastructure.Data.UsersDbContext dbContext) { }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        diagnostics.Where(IsHum0009).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Analyze_LifecycleServiceOutsideHosting_Fires()
    {
        var source = Stubs + """

            namespace Humans.Infrastructure.Jobs
            {
                public sealed class SomeHostedJob :
                    Microsoft.Extensions.Hosting.IHostedLifecycleService
                {
                    public void Run(Humans.Infrastructure.Data.UsersDbContext dbContext) { }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        diagnostics.Where(IsHum0009).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Analyze_FieldReference_Fires()
    {
        var source = Stubs + """

            namespace Humans.Infrastructure.Jobs
            {
                public sealed class SomeJob
                {
                    private readonly Humans.Infrastructure.Data.UsersDbContext _db = null!;
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        diagnostics.Where(IsHum0009).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Analyze_MethodParameter_Fires()
    {
        var source = Stubs + """

            namespace Humans.Infrastructure.Jobs
            {
                public sealed class SomeJob
                {
                    public void Run(Humans.Infrastructure.Data.UsersDbContext db) { }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        diagnostics.Where(IsHum0009).Should().ContainSingle();
    }

    [HumansFact]
    public async Task Analyze_BaseClassTypeArgument_Fires()
    {
        // Pins the recursive type-argument walk in TypeReferences. Without it
        // the analyzer would silently miss UserStore<…, UsersDbContext, …>
        // — the LoggingUserStoreDecorator case that motivated the walk.
        var source = Stubs + """

            namespace System.Identity
            {
                public class UserStore<TUser, TContext> where TContext : class { }
            }

            namespace Humans.Infrastructure.Identity
            {
                public sealed class LoggingUserStoreDecorator
                    : System.Identity.UserStore<object, Humans.Infrastructure.Data.UsersDbContext>
                {
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        var hits = diagnostics.Where(IsHum0009).ToList();
        hits.Should().ContainSingle();
        hits[0].Severity.Should().Be(DiagnosticSeverity.Error);
    }

    [HumansFact]
    public async Task Message_UsedDbContext_NamesItsType()
    {
        // Detection is structural (any DbContext-derived type), so the message
        // must name the actual context used rather than a hardcoded
        // "UsersDbContext".
        var source = Stubs + """

            namespace Humans.Infrastructure.Jobs
            {
                public sealed class SomeJob
                {
                    public SomeJob(Humans.Infrastructure.Data.SystemSettingsDbContext dbContext)
                    {
                    }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(
            new SectionRulesAnalyzer(),
            "Humans.Infrastructure",
            source);

        diagnostics.Should().ContainSingle(d =>
            IsHum0009(d) && d.GetMessage().Contains("SystemSettingsDbContext", StringComparison.Ordinal));
    }

    private static async Task<int> CountInSectionAsync(string type, string ns = "Humans.Sample.Services")
    {
        var source = "using Microsoft.EntityFrameworkCore;\nusing Humans.Infrastructure.Data;\n" + Stubs + $$"""

            namespace Microsoft.EntityFrameworkCore
            {
                public interface IDbContextFactory<TContext> where TContext : DbContext { }
            }

            namespace Humans.Base.Interfaces
            {
                public interface ISection { }
            }

            namespace Humans.Sample
            {
                public sealed class Section : Humans.Base.Interfaces.ISection { }
            }

            namespace {{ns}}
            {
                {{type}}
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(new SectionRulesAnalyzer(), "Humans.Sample", source);
        return diagnostics.Count(IsHum0009);
    }

    [HumansTheory]
    [Xunit.InlineData("internal sealed class S { public S(UsersDbContext db) { } }")]
    [Xunit.InlineData("internal sealed class S(UsersDbContext db) { public object Db => db; }")]
    [Xunit.InlineData("internal sealed class S { public S(IDbContextFactory<UsersDbContext> factory) { } }")]
    [Xunit.InlineData("internal sealed class S { public S(DbContext db) { } }")]
    [Xunit.InlineData("internal sealed class S { public S(IDbContextFactory<DbContext> factory) { } }")]
    [Xunit.InlineData("internal sealed class S<TContext> where TContext : DbContext { public S(TContext db) { } }")]
    [Xunit.InlineData("internal sealed class S<TContext> where TContext : DbContext { public S(IDbContextFactory<TContext> factory) { } }")]
    [Xunit.InlineData("internal sealed class S<TContext> where TContext : UsersDbContext { public S(IDbContextFactory<TContext> factory) { } }")]
    public async Task SectionClass_TakesAnyContextOrFactory_Fires(string type) =>
        (await CountInSectionAsync(type)).Should().Be(1);

    [HumansTheory]
    [Xunit.InlineData("internal static class S { public static T Echo<T>(T value) where T : System.IComparable<T> => value; }")]
    [Xunit.InlineData("internal interface INode<T> where T : INode<T> { } internal sealed class S<T> where T : INode<T> { public T Node = default!; }")]
    public async Task SelfReferencingConstraint_NoContext_IsSilent(string type) =>
        (await CountInSectionAsync(type)).Should().Be(0);

    [HumansFact]
    public async Task SectionDataLayer_BareDbContext_IsSilent() =>
        (await CountInSectionAsync("internal sealed class Interceptor { public void Saving(DbContext db) { } }", "Humans.Sample.Data"))
            .Should().Be(0);

    [HumansFact]
    public async Task SharedPlumbing_BareDbContext_IsSilent()
    {
        var source = Stubs + """

            namespace Humans.Base.Hosting
            {
                public static class SectionMigrationRunner
                {
                    public static void Migrate(Microsoft.EntityFrameworkCore.DbContext db) { }
                }
            }
            """;

        var diagnostics = await AnalyzerTestHarness.RunAsync(new SectionRulesAnalyzer(), "Humans.Base", source);

        diagnostics.Where(IsHum0009).Should().BeEmpty();
    }
}
