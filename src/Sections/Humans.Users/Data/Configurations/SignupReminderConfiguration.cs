using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Users.Data.Configurations;

internal sealed class SignupReminderConfiguration : IEntityTypeConfiguration<SignupReminder>
{
    public void Configure(EntityTypeBuilder<SignupReminder> builder)
    {
        builder.ToTable("user_signup_reminders");
        builder.HasKey(r => r.UserId);
        builder.Property(r => r.UserId).ValueGeneratedNever();
        builder.Property(r => r.Stage)
            .HasConversion<string>()
            .HasMaxLength(50)
            .IsRequired();
        builder.Property(r => r.SentAt).IsRequired();

        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<SignupReminder>(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
