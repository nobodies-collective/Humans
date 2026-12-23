namespace Humans.Users.Domain;

/// <summary>One row (<see cref="SingletonId"/>), edited on /Settings#users. Every value is days since the last sign-in.</summary>
internal sealed class SignupReminderSettings
{
    public const int SingletonId = 1;

    public int Id { get; init; } = SingletonId;

    public int FirstReminderDays { get; set; } = 7;

    public int SecondReminderDays { get; set; } = 30;

    public int FinalWarningDays { get; set; } = 55;

    /// <summary>When the deletion is requested; the erasure follows after the deletion grace period.</summary>
    public int DeletionDays { get; set; } = 60;
}
