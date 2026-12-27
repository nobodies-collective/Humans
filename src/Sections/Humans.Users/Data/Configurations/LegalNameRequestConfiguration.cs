using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Users.Data.Configurations;

internal sealed class LegalNameRequestConfiguration : IEntityTypeConfiguration<LegalNameRequest>
{
    public void Configure(EntityTypeBuilder<LegalNameRequest> builder)
    {
        builder.ToTable("user_legal_name_requests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.FirstName).IsRequired().HasMaxLength(LegalNameRequest.NameMaxLength);
        builder.Property(r => r.LastName).IsRequired().HasMaxLength(LegalNameRequest.NameMaxLength);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.UserId).IsUnique();
    }
}
