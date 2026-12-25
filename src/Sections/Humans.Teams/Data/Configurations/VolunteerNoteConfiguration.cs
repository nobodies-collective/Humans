using Humans.Teams.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Teams.Data.Configurations;

internal sealed class VolunteerNoteConfiguration : IEntityTypeConfiguration<VolunteerNote>
{
    public void Configure(EntityTypeBuilder<VolunteerNote> builder)
    {
        builder.ToTable("team_volunteer_notes");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.Text)
            .IsRequired()
            .HasMaxLength(2000);

        builder.Property(n => n.CreatedAt).IsRequired();

        builder.HasOne(n => n.Team)
            .WithMany()
            .HasForeignKey(n => n.TeamId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(n => n.TeamId);
        builder.HasIndex(n => n.UserId);
    }
}
