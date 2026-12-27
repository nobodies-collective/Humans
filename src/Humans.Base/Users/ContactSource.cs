namespace Humans.Users.Contracts;

/// <summary>Stored by name: never rename.</summary>
public enum ContactSource
{
    Manual = 0,

    MailerLite = 1,

    TicketTailor = 2,

    /// <summary>Signed up for the newsletter on Humans.</summary>
    SelfSignup = 3,
}
