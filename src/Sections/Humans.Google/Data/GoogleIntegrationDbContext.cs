using Humans.Google.Data.Configurations;
using Humans.Google.Domain;
using Microsoft.EntityFrameworkCore;

namespace Humans.Google.Data;

internal sealed class GoogleIntegrationDbContext(DbContextOptions<GoogleIntegrationDbContext> options)
    : DbContext(options)
{
    public DbSet<DriveSyncRejection> DriveSyncRejections => Set<DriveSyncRejection>();
    public DbSet<TeamGoogleResource> GoogleResources => Set<TeamGoogleResource>();
    public DbSet<GoogleSyncOutboxEntry> GoogleSyncOutboxEvents => Set<GoogleSyncOutboxEntry>();
    public DbSet<SyncServiceSettings> SyncServiceSettings => Set<SyncServiceSettings>();
    public DbSet<GoogleSyncLogEntry> GoogleSyncLog => Set<GoogleSyncLogEntry>();
    public DbSet<WorkspaceIdentityRecord> WorkspaceIdentities => Set<WorkspaceIdentityRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfiguration(new GoogleResourceConfiguration());
        builder.ApplyConfiguration(new DriveSyncRejectionConfiguration());
        builder.ApplyConfiguration(new GoogleSyncOutboxEntryConfiguration());
        builder.ApplyConfiguration(new SyncServiceSettingsConfiguration());
        builder.ApplyConfiguration(new GoogleSyncLogEntryConfiguration());
        builder.ApplyConfiguration(new WorkspaceIdentityRecordConfiguration());
    }
}
