using System.Security.Cryptography;
using Humans.Audit.Contracts;
using Humans.Base.Authorization;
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
    IAuditLogService audit,
    ICurrentUserContext caller,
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
        var actorUserId = caller.RequireUserId();
        var address = request.Email.Trim();

        if (await ResolveContactAsync(address, request, ct) is not { } user)
            return;

        var signup = new NewsletterSignup
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Categories = [.. request.Categories.Where(c => !c.IsAlwaysOn()).Distinct()],
            RequestedAt = clock.GetCurrentInstant(),
            RequestIpAddress = origin.IpAddress.Truncate(45),
            RequestUserAgent = origin.UserAgent.Truncate(500),
        };
        await repository.AddAsync(signup, ct);
        await audit.LogAsync(EmailAuditActions.NewsletterSignupRequested, AuditSubjectTypes.User, user.Id,
            "Newsletter signup entered; waiting for confirmation", actorUserId);

        var token = _protector.Protect(signup.Id.ToString());
        var url = $"{emailSettings.Value.BaseUrl.TrimEnd('/')}/Email/Newsletter/{Uri.EscapeDataString(token)}";
        await emailService.SendAsync(
            emails.ConfirmSignup(user.Id, address, user.BurnerName, url, user.PreferredLanguage), ct);
    }

    /// <summary>
    /// An unverified row proves nothing about who owns the address, so its account never takes the signup.
    /// Null when the address cannot take one.
    /// </summary>
    private async Task<UserInfo?> ResolveContactAsync(string address, NewsletterSignupRequest request, CancellationToken ct)
    {
        var rows = await userEmails.FindByAddressAsync(address, aliased: true, verifiedOnly: false, ct);
        var owners = rows.Where(r => r.IsVerified).Select(r => r.UserId).Distinct().ToList();
        if (owners.Count == 1)
            return await users.GetUserInfoAsync(owners[0], ct);
        if (owners.Count > 1 || rows.Count > 1)
        {
            logger.LogWarning("Newsletter signup skipped: the address is on more than one account");
            return null;
        }

        var provisioned = rows.Count == 1
            ? await provisioning.ReplaceUnverifiedEmailAsync(
                rows[0].UserId, rows[0].Id, address, request.Name, ContactSource.SelfSignup, ct)
            : await provisioning.FindOrCreateUserByEmailAsync(address, request.Name, ContactSource.SelfSignup, ct);
        if (provisioned.UserId is not { } userId)
            return null;

        if (provisioned.Created && request.Language.IsSupportedCultureCode())
            await userWrite.SetPreferredLanguageAsync(userId, request.Language, ct);
        return await users.GetUserInfoAsync(userId, ct);
    }

    public async Task<NewsletterLinkResult> CheckAsync(string token, CancellationToken ct = default) =>
        (await ReadAsync(token, ct)).Result;

    public async Task<NewsletterLinkResult> ConfirmAsync(string token, RequestOrigin origin, CancellationToken ct = default)
    {
        var (result, signup, user) = await ReadAsync(token, ct);
        if (result.Status != NewsletterLinkStatus.Pending)
            return result;

        // Preferences first: a crash in between leaves the link usable, and applying them again changes nothing.
        var signedUp = await ApplyChoicesAsync(signup!, user!, ct);
        await repository.MarkConfirmedAsync(signup!.Id, clock.GetCurrentInstant(),
            origin.IpAddress.Truncate(45), origin.UserAgent.Truncate(500), ct);
        return Confirmed(user!.Id) with { SignedUp = signedUp };
    }

    private async Task<bool> ApplyChoicesAsync(NewsletterSignup signup, UserInfo user, CancellationToken ct)
    {
        var recorded = (await preferences.GetPreferencesReadOnlyAsync(user.Id, ct)).ToDictionary(p => p.Category);
        // Unticked boxes only mean something for a contact this form created. For anyone else they are the form's defaults.
        var isNewContact = user.ContactSource == ContactSource.SelfSignup && user.LastSignInAt is null;
        var signedUp = false;

        foreach (var category in MessageCategoryExtensions.ActiveCategories.Where(c => !c.IsAlwaysOn()))
        {
            var current = recorded.GetValueOrDefault(category);
            var chosen = signup.Categories.Contains(category);
            var apply = chosen
                ? current is not { OptedOut: true } || current.UpdatedAt <= signup.RequestedAt
                : isNewContact && current is null;
            if (!apply)
                continue;

            var outcome = await preferences.UpdatePreferenceAsync(
                user.Id, category, optedOut: !chosen, inboxEnabled: current?.InboxEnabled ?? true, PreferenceSource, ct);
            signedUp |= chosen && outcome == PreferenceUpdateOutcome.Success;
        }

        return signedUp;
    }

    private async Task<(NewsletterLinkResult Result, NewsletterSignup? Signup, UserInfo? User)> ReadAsync(
        string token, CancellationToken ct)
    {
        Guid signupId;
        try
        {
            signupId = Guid.Parse(_protector.Unprotect(token));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            logger.LogWarning("Unreadable newsletter signup link");
            return (new(NewsletterLinkStatus.Invalid), null, null);
        }

        // An erased account took its signups with it; a merged one answers as its survivor.
        if (await repository.GetAsync(signupId, ct) is not { } signup
            || await users.GetUserInfoAsync(signup.UserId, ct) is not { } user)
            return (new(NewsletterLinkStatus.Invalid), null, null);

        if (clock.GetCurrentInstant() - signup.RequestedAt > LinkLifetime)
            return (new(NewsletterLinkStatus.Expired), signup, user);

        return (signup.ConfirmedAt is null ? new(NewsletterLinkStatus.Pending) : Confirmed(user.Id), signup, user);
    }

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
