using Humans.Roles.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Roles.Data.Configurations;

internal sealed class RoleStepDownConfiguration : IEntityTypeConfiguration<RoleStepDown>
{
    public void Configure(EntityTypeBuilder<RoleStepDown> builder)
    {
        builder.ToTable("role_step_downs");

        builder.HasKey(h => h.Id);

        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(h => h.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(h => h.InProgress).HasMaxLength(RoleStepDown.AnswerMaxLength);
        builder.Property(h => h.WhereThingsAre).HasMaxLength(RoleStepDown.AnswerMaxLength);
        builder.Property(h => h.WhoToTalkTo).HasMaxLength(RoleStepDown.AnswerMaxLength);
        builder.Property(h => h.WishIdKnown).HasMaxLength(RoleStepDown.AnswerMaxLength);

        builder.HasIndex(h => h.UserId);
    }
}
