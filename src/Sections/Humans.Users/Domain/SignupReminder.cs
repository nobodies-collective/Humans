using NodaTime;

namespace Humans.Users.Domain;

/// <summary>Stored by name: never rename.</summary>
internal enum SignupReminderStage
{
    First = 0,
    Second = 1,
    FinalWarning = 2,
}

/// <summary>
/// The last reminder sent to a person who never finished signing up. It counts only while
/// <see cref="SentAt"/> is later than their last sign-in: signing in starts the reminders over.
/// </summary>
internal sealed class SignupReminder
{
    public Guid UserId { get; init; }

    public SignupReminderStage Stage { get; set; }

    public Instant SentAt { get; set; }
}
