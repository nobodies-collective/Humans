using Humans.Email.Contracts;
using NodaTime;

namespace Humans.Email.Domain;

/// <summary>
/// One newsletter signup and the evidence of its consent. Pending until <see cref="ConfirmedAt"/> is set: a pending
/// signup changes no <see cref="CommunicationPreference"/>, because a preference is what authorizes a send.
/// </summary>
internal sealed class NewsletterSignup
{
    public Guid Id { get; init; }

    public Guid UserId { get; set; }

    public List<MessageCategory> Categories { get; init; } = [];

    public Instant RequestedAt { get; init; }

    public string RequestIpAddress { get; init; } = string.Empty;

    public string RequestUserAgent { get; init; } = string.Empty;

    public Instant? ConfirmedAt { get; set; }

    public string? ConfirmIpAddress { get; set; }

    public string? ConfirmUserAgent { get; set; }
}
