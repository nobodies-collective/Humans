namespace Humans.Users.Models;

/// <summary>Days since the last sign-in.</summary>
internal sealed class SignupReminderSettingsViewModel
{
    public int FirstReminderDays { get; set; }
    public int SecondReminderDays { get; set; }
    public int FinalWarningDays { get; set; }
    public int DeletionDays { get; set; }
}
