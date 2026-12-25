using Humans.Base.Interfaces;
using Humans.Email.Contracts;

namespace Humans.Email.Services;

/// <summary>Newsletter signup with double opt-in.</summary>
internal interface INewsletterSignupService : IApplicationService
{
    /// <summary>
    /// Only emails the confirmation link, which carries the whole request: nothing proves the address yet. Looks the
    /// same whatever happens to the address, so the form never says who has an account.
    /// </summary>
    Task RequestAsync(NewsletterSignupRequest request, RequestOrigin origin, CancellationToken ct = default);

    /// <summary>Reads only: mail scanners open links.</summary>
    Task<NewsletterLinkResult> CheckAsync(string token, CancellationToken ct = default);

    /// <summary>Finds or creates the contact and applies the choices once. A category turned off after the signup was made stays off.</summary>
    Task<NewsletterLinkResult> ConfirmAsync(string token, RequestOrigin origin, CancellationToken ct = default);
}

internal sealed record NewsletterSignupRequest(
    string Email, string? Name, string Language, IReadOnlyCollection<MessageCategory> Categories);

/// <summary>Kept as evidence of the consent.</summary>
internal sealed record RequestOrigin(string IpAddress, string UserAgent)
{
    public static RequestOrigin Of(HttpContext context) => new(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        context.Request.Headers.UserAgent.ToString());
}

internal enum NewsletterLinkStatus
{
    Invalid,
    Expired,
    Pending,
    Confirmed,
}

/// <summary>
/// <paramref name="PreferencesToken"/> opens the guest preferences page and is set only when confirmed.
/// <paramref name="SignedUp"/> is true only when this call turned a chosen category on.
/// </summary>
internal sealed record NewsletterLinkResult(
    NewsletterLinkStatus Status, string? PreferencesToken = null, bool SignedUp = false);
