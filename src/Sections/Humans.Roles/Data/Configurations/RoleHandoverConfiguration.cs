using Humans.Roles.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Roles.Data.Configurations;

internal sealed class RoleHandoverConfiguration : IEntityTypeConfiguration<RoleHandover>
{
    public void Configure(EntityTypeBuilder<RoleHandover> builder)
    {
        builder.ToTable("role_handovers");

        builder.HasKey(h => h.Id);

        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(h => h.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(h => h.InProgress).HasMaxLength(RoleHandover.AnswerMaxLength);
        builder.Property(h => h.WhereThingsAre).HasMaxLength(RoleHandover.AnswerMaxLength);
        builder.Property(h => h.WhoToTalkTo).HasMaxLength(RoleHandover.AnswerMaxLength);
        builder.Property(h => h.WishIdKnown).HasMaxLength(RoleHandover.AnswerMaxLength);

        builder.HasIndex(h => h.UserId);
    }
}
