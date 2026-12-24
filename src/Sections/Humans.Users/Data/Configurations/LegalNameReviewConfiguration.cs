using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Users.Data.Configurations;

internal sealed class LegalNameReviewConfiguration : IEntityTypeConfiguration<LegalNameReview>
{
    public void Configure(EntityTypeBuilder<LegalNameReview> builder)
    {
        builder.ToTable("user_legal_name_reviews");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.FirstName).IsRequired().HasMaxLength(LegalNameReview.NameMaxLength);
        builder.Property(r => r.LastName).IsRequired().HasMaxLength(LegalNameReview.NameMaxLength);
        builder.HasOne<User>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(r => r.UserId).IsUnique();
    }
}
