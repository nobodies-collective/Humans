using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;

namespace Humans.Web.Tests.Architecture.Rules;

/// <summary>Services reach the database only through repositories (design-rules.md, *Repository layer*).</summary>
public class ApplicationServicesTakeNoDbContextRule
{
    [HumansFact]
    public void ApplicationServices_Constructors_TakeNoUsersDbContext()
    {
        var violations = ApplicationSweepScope.ServiceTypes()
            .SelectMany(t =>
                t.GetConstructors()
                    .SelectMany(c => c.GetParameters())
                    .Where(p => typeof(DbContext).IsAssignableFrom(p.ParameterType)
                                || IsDbContextFactory(p.ParameterType))
                    .Select(p => $"{t.FullName}: ctor param '{p.ParameterType.Name}'"))
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToList();

        violations.Should().BeEmpty(
            because: "application services must access the database through IRepository, " +
                     "never by injecting UsersDbContext or IDbContextFactory directly " +
                     "(design-rules.md, *Repository layer* and *Section caching pattern*)");
    }

    private static bool IsDbContextFactory(Type t)
    {
        if (!t.IsGenericType) return false;
        var def = t.GetGenericTypeDefinition();
        return def == typeof(IDbContextFactory<>);
    }
}
