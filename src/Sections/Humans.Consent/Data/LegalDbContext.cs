using Microsoft.EntityFrameworkCore;
using Humans.Consent.Domain;

namespace Humans.Consent.Data;

internal sealed class LegalDbContext(DbContextOptions<LegalDbContext> options)
    : DbContext(options)
{
    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();
    public DbSet<ConsentReview> ConsentReviews => Set<ConsentReview>();
    public DbSet<ConsentReminder> ConsentReminders => Set<ConsentReminder>();
    public DbSet<HoldName> HoldNames => Set<HoldName>();
    public DbSet<NameCheck> NameChecks => Set<NameCheck>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfiguration(new LegalDocumentConfiguration());
        builder.ApplyConfiguration(new DocumentVersionConfiguration());
        builder.ApplyConfiguration(new ConsentRecordConfiguration());
        builder.ApplyConfiguration(new ConsentReviewConfiguration());
        builder.ApplyConfiguration(new ConsentReminderConfiguration());
        builder.ApplyConfiguration(new HoldNameConfiguration());
        builder.ApplyConfiguration(new NameCheckConfiguration());
    }
}
