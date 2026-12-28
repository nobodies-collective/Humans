using Humans.Email.Contracts;
using NodaTime;

namespace Humans.Email.Domain;

/// <summary>
/// One confirmed newsletter signup: the evidence of its consent. A signup nobody confirmed exists only in the link
/// that was emailed, so an unproven address leaves no account and no row here.
/// </summary>
internal sealed class NewsletterSignup
{
    public Guid Id { get; init; }

    public Guid UserId { get; set; }

    public List<MessageCategory> Categories { get; init; } = [];

    public Instant RequestedAt { get; init; }

    public string RequestIpAddress { get; init; } = string.Empty;

    public string RequestUserAgent { get; init; } = string.Empty;

    public Instant ConfirmedAt { get; init; }

    public string ConfirmIpAddress { get; init; } = string.Empty;

    public string ConfirmUserAgent { get; init; } = string.Empty;
}
