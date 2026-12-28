using System.Security.Cryptography;
using System.Text.Json;
using Humans.Base.Configuration;
using Humans.Base.Extensions;
using Humans.Email.Contracts;
using Humans.Email.Data;
using Humans.Email.Domain;
using Humans.Gdpr.Contracts;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Email.Services;

internal sealed class NewsletterSignupService(
    INewsletterSignupRepository repository,
    IUserEmailService userEmails,
    IUserService users,
    IUserWrite userWrite,
    IAccountProvisioningService provisioning,
    ICommunicationPreferenceManagement preferences,
    IUnsubscribeTokenProvider preferenceTokens,
    IEmailService emailService,
    NewsletterEmails emails,
    IDataProtectionProvider dataProtection,
    IOptions<EmailSettings> emailSettings,
    IClock clock,
    ILogger<NewsletterSignupService> logger) : INewsletterSignupService, IUserDataContributor, IUserMerge
{
    internal const string NewsletterSignupsSlice = "NewsletterSignups";

    /// <summary>MailerLite's import reads this name to tell a person's own choice from a synced one.</summary>
    internal const string PreferenceSource = "NewsletterSignup";

    internal static readonly Duration LinkLifetime = Duration.FromDays(7);

    // Changing the purpose voids every link already sent.
    private readonly IDataProtector _protector = dataProtection.CreateProtector("NewsletterSignup");

    public async Task RequestAsync(NewsletterSignupRequest request, RequestOrigin origin, CancellationToken ct = default)
    {
        var address = request.Email.Trim();
        var (owners, claims) = await FindAddressAsync(address, ct);
        if (owners.Count > 1 || (owners.Count == 0 && claims.Count > 1))
        {
            logger.LogWarning("Newsletter signup skipped: the address is on more than one account");
            return;
        }

        var link = new SignupLink(Guid.NewGuid(), address, request.Name, request.Language,
            [.. request.Categories.Where(c => !c.IsAlwaysOn()).Distinct()],
            clock.GetCurrentInstant().ToUnixTimeMilliseconds(),
            origin.IpAddress.Truncate(45), origin.UserAgent.Truncate(500));
        var token = _protector.Protect(JsonSerializer.Serialize(link));
        var url = $"{emailSettings.Value.BaseUrl.TrimEnd('/')}/Email/Newsletter/{Uri.EscapeDataString(token)}";

        var owner = owners.Count == 1 ? await users.GetUserInfoAsync(owners[0], ct) : null;
        var name = owner?.BurnerName ?? (string.IsNullOrWhiteSpace(request.Name) ? address.Split('@')[0] : request.Name);
        await emailService.SendAsync(
            emails.ConfirmSignup(owner?.Id, address, name, url, owner?.PreferredLanguage ?? request.Language), ct);
    }

    private async Task<(List<Guid> Owners, List<UserEmailRowSnapshot> Claims)> FindAddressAsync(
        string address, CancellationToken ct)
    {
        var rows = await userEmails.FindByAddressAsync(address, aliased: true, verifiedOnly: false, ct);
        return ([.. rows.Where(r => r.IsVerified).Select(r => r.UserId).Distinct()], [.. rows.Where(r => !r.IsVerified)]);
    }

    /// <summary>
    /// Only after the click, which proves the address. Another account's unverified claim to it proves nothing, so
    /// that account never takes the signup. Null when the address cannot take one.
    /// </summary>
    private async Task<UserInfo?> ResolveContactAsync(SignupLink link, CancellationToken ct)
    {
        var (owners, claims) = await FindAddressAsync(link.Email, ct);
        if (owners.Count == 1)
            return await users.GetUserInfoAsync(owners[0], ct);
        if (owners.Count > 1 || claims.Count > 1)
        {
            logger.LogWarning("Newsletter signup refused: the address is on more than one account");
            return null;
        }

        var provisioned = claims.Count == 1
            ? await provisioning.ReplaceUnverifiedEmailAsync(
                claims[0].UserId, claims[0].Id, link.Email, link.Name, ContactSource.SelfSignup, ct)
            : await provisioning.FindOrCreateUserByEmailAsync(link.Email, link.Name, ContactSource.SelfSignup, ct);
        if (provisioned.UserId is not { } userId)
            return null;

        if (provisioned.Created && link.Language.IsSupportedCultureCode())
            await userWrite.SetPreferredLanguageAsync(userId, link.Language, ct);
        return await users.GetUserInfoAsync(userId, ct);
    }

    public async Task<NewsletterLinkResult> CheckAsync(string token, CancellationToken ct = default) =>
        (await ReadAsync(token, ct)).Result;

    public async Task<NewsletterLinkResult> ConfirmAsync(string token, RequestOrigin origin, CancellationToken ct = default)
    {
        var (result, link) = await ReadAsync(token, ct);
        if (result.Status != NewsletterLinkStatus.Pending)
            return result;
        if (await ResolveContactAsync(link!, ct) is not { } user)
            return new(NewsletterLinkStatus.Invalid);

        var requestedAt = Instant.FromUnixTimeMilliseconds(link!.RequestedAt);
        // Preferences first: a crash in between leaves the link usable, and applying them again changes nothing.
        var signedUp = await ApplyChoicesAsync(link.Categories, requestedAt, user, ct);
        await repository.AddAsync(new NewsletterSignup
        {
            Id = link.Id,
            UserId = user.Id,
            Categories = [.. link.Categories],
            RequestedAt = requestedAt,
            RequestIpAddress = link.IpAddress,
            RequestUserAgent = link.UserAgent,
            ConfirmedAt = clock.GetCurrentInstant(),
            ConfirmIpAddress = origin.IpAddress.Truncate(45),
            ConfirmUserAgent = origin.UserAgent.Truncate(500),
        }, ct);
        return Confirmed(user.Id) with { SignedUp = signedUp };
    }

    private async Task<bool> ApplyChoicesAsync(
        List<MessageCategory> categories, Instant requestedAt, UserInfo user, CancellationToken ct)
    {
        var recorded = (await preferences.GetPreferencesReadOnlyAsync(user.Id, ct)).ToDictionary(p => p.Category);
        // Unticked boxes only mean something for a contact this form created. For anyone else they are the form's defaults.
        var isNewContact = user.ContactSource == ContactSource.SelfSignup && user.LastSignInAt is null;
        var signedUp = false;

        foreach (var category in MessageCategoryExtensions.ActiveCategories.Where(c => !c.IsAlwaysOn()))
        {
            var current = recorded.GetValueOrDefault(category);
            var chosen = categories.Contains(category);
            var apply = chosen
                ? current is not { OptedOut: true } || current.UpdatedAt <= requestedAt
                : isNewContact && current is null;
            if (!apply)
                continue;

            var outcome = await preferences.UpdatePreferenceAsync(
                user.Id, category, optedOut: !chosen, inboxEnabled: current?.InboxEnabled ?? true, PreferenceSource, ct, renew: chosen);
            signedUp |= chosen && outcome == PreferenceUpdateOutcome.Success;
        }

        return signedUp;
    }

    private async Task<(NewsletterLinkResult Result, SignupLink? Link)> ReadAsync(string token, CancellationToken ct)
    {
        SignupLink link;
        try
        {
            link = JsonSerializer.Deserialize<SignupLink>(_protector.Unprotect(token))!;
        }
        catch (CryptographicException)
        {
            logger.LogWarning("Unreadable newsletter signup link");
            return (new(NewsletterLinkStatus.Invalid), null);
        }

        if (clock.GetCurrentInstant() - Instant.FromUnixTimeMilliseconds(link.RequestedAt) > LinkLifetime)
            return (new(NewsletterLinkStatus.Expired), link);

        var confirmed = await repository.GetAsync(link.Id, ct);
        return (confirmed is null ? new(NewsletterLinkStatus.Pending) : Confirmed(confirmed.UserId), link);
    }

    /// <summary>The emailed link's content. Renaming a member breaks links already sent.</summary>
    private sealed record SignupLink(
        Guid Id, string Email, string? Name, string Language, List<MessageCategory> Categories, long RequestedAt,
        string IpAddress, string UserAgent);

    // A System token opens the page without its "unsubscribe from..." banner.
    private NewsletterLinkResult Confirmed(Guid userId) =>
        new(NewsletterLinkStatus.Confirmed, preferenceTokens.GenerateToken(userId, MessageCategory.System));

    public Task ReassignAsync(Guid sourceUserId, Guid targetUserId, Guid actorUserId, Instant updatedAt,
        CancellationToken cancellationToken) =>
        repository.ReassignAsync(sourceUserId, targetUserId, cancellationToken);

    public async Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct)
    {
        var rows = await repository.GetByUserIdAsync(userId, ct);
        return
        [
            new UserDataSlice(NewsletterSignupsSlice, rows.OrderBy(s => s.RequestedAt).Select(s => new
            {
                s.Categories,
                RequestedAt = s.RequestedAt.ToIso8601(),
                s.RequestIpAddress,
                s.RequestUserAgent,
                ConfirmedAt = s.ConfirmedAt.ToIso8601(),
                s.ConfirmIpAddress,
                s.ConfirmUserAgent,
            }).ToList()),
        ];
    }

    private static readonly IReadOnlyDictionary<string, string?> Erasure =
        new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [NewsletterSignupsSlice] = null,
        };

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => Erasure;

    public Task EraseForUserAsync(Guid userId, CancellationToken ct) => repository.DeleteAllForUserAsync(userId, ct);
}
