using Humans.Email.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Email.Data;

internal sealed class NewsletterSignupConfiguration : IEntityTypeConfiguration<NewsletterSignup>
{
    public void Configure(EntityTypeBuilder<NewsletterSignup> builder)
    {
        builder.ToTable("email_newsletter_signups");

        builder.HasKey(s => s.Id);

        builder.PrimitiveCollection(s => s.Categories)
            .ElementType(e => e.HasConversion<string>());

        builder.Property(s => s.RequestIpAddress).HasMaxLength(45).IsRequired();
        builder.Property(s => s.RequestUserAgent).HasMaxLength(500).IsRequired();
        builder.Property(s => s.ConfirmIpAddress).HasMaxLength(45).IsRequired();
        builder.Property(s => s.ConfirmUserAgent).HasMaxLength(500).IsRequired();

        builder.HasIndex(s => s.UserId);
    }
}
