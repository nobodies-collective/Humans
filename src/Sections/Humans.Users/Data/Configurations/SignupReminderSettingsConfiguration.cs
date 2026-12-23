using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Humans.Users.Data.Configurations;

internal sealed class SignupReminderSettingsConfiguration : IEntityTypeConfiguration<SignupReminderSettings>
{
    public void Configure(EntityTypeBuilder<SignupReminderSettings> builder)
    {
        builder.ToTable("user_signup_reminder_settings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        // No seed: the row is created on first save; until then the defaults apply.
    }
}
