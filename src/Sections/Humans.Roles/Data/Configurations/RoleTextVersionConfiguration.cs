using Humans.Roles.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Roles.Data.Configurations;

internal sealed class RoleTextVersionConfiguration : IEntityTypeConfiguration<RoleTextVersion>
{
    public void Configure(EntityTypeBuilder<RoleTextVersion> builder)
    {
        builder.ToTable("role_text_versions");

        builder.HasKey(v => v.Id);

        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(v => v.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(v => v.Kind).HasConversion<string>().HasMaxLength(50);
        builder.Property(v => v.Text).HasMaxLength(Role.RunBookMaxLength);

        builder.HasIndex(v => v.SavedByUserId);
    }
}
