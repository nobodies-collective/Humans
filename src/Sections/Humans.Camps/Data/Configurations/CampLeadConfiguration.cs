using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Camps.Data.Configurations;

internal sealed class CampLeadConfiguration : IEntityTypeConfiguration<CampLead>
{
    public void Configure(EntityTypeBuilder<CampLead> builder)
    {
        builder.ToTable("camp_leads");

        builder.HasOne(l => l.Camp)
            .WithMany()
            .HasForeignKey(l => l.CampId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(l => new { l.CampId, l.UserId })
            .IsUnique()
            .HasDatabaseName("IX_camp_leads_unique");

        builder.HasIndex(l => l.UserId);
    }
}
