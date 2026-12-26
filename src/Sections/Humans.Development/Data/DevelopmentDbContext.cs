using Humans.Development.Data.Configurations;
using Humans.Development.Domain;
using Microsoft.EntityFrameworkCore;

namespace Humans.Development.Data;

/// <summary>Registered outside Production only, so its table never exists there. Nothing reads or writes the table; a
/// migration will drop it.</summary>
internal sealed class DevelopmentDbContext(DbContextOptions<DevelopmentDbContext> options) : DbContext(options)
{
    public DbSet<DemoLedgerEntry> DemoLedger => Set<DemoLedgerEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfiguration(new DemoLedgerEntryConfiguration());
    }
}
