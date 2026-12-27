using Humans.Agent.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Humans.Agent.Tests;

internal static class AgentTestDb
{
    /// <summary>A factory over the same store as <paramref name="db"/>.</summary>
    public static TestDbContextFactory<AgentDbContext> Factory(this AgentDbContext db) =>
        new((DbContextOptions<AgentDbContext>)db.GetService<IDbContextOptions>());
}
