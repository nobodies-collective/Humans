using System.Globalization;
using System.Resources;
using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Consent.Contracts;
using Humans.Email.Contracts;
using Humans.Notifications.Contracts;
using Humans.Users.Contracts;
using Humans.Users.Data.Repositories;
using NodaTime;

namespace Humans.Users.Services;

/// <summary>
/// Locks a legal name once a consent reviewer has cleared the person. After that it changes only by an approved
/// request, or after a reviewer asks the person to fix it.
/// </summary>
internal sealed class LegalNameService(
    IUserRepository repo,
    IUserManagement users,
    IConsentService consent,
    UsersCaller usersCaller,
    IEmailService emailService,
    UsersEmails emails,
    INotificationEmitter notifications,
    IAuditLogService auditLog,
    IClock clock,
    ILogger<LegalNameService> logger)
{
    private static readonly ResourceManager NoticeResources = new(typeof(UsersResource));

    /// <summary>
    /// A fix is stored here, not as a consent flag: flagging withdraws the approval, which drops a Colaborador or
    /// Asociado from their tier team.
    /// </summary>
    public async Task<bool> IsLockedAsync(UserInfo person, CancellationToken ct = default) =>
        person.HasRequiredNameFields
        && (await consent.GetConsentReviewAsync(person.Id, ct)).IsApproved
        && await repo.GetLegalNameReviewAsync(person.Id, ct) is not { FixAsked: true };

    public Task<LegalNameReview?> GetReviewAsync(Guid userId, CancellationToken ct = default) =>
        repo.GetLegalNameReviewAsync(userId, ct);

    public Task<IReadOnlyList<LegalNameReview>> GetReviewsAsync(CancellationToken ct = default) =>
        repo.GetLegalNameReviewsAsync(ct);

    /// <summary>True when a reviewer has something to do: a change to decide, or a name edited since the fix was asked.</summary>
    public static bool NeedsReviewer(LegalNameReview review, UserInfo person) =>
        !review.FixAsked || !IsName(person, review.FirstName, review.LastName);

    /// <summary>Replaces the caller's earlier request. False when their name isn't locked, so they can just edit it.</summary>
    public async Task<bool> RequestChangeAsync(string firstName, string lastName, CancellationToken ct = default)
    {
        var userId = await usersCaller.RequireUserIdAsync(ct);
        if (await users.GetUserInfoAsync(userId, ct) is not { IsTombstone: false } person || !await IsLockedAsync(person, ct))
            return false;

        await SaveRequestAsync(userId, firstName, lastName, ct);
        return true;
    }

    /// <summary>Unchecked: the demo story calls it for accounts nobody cleared.</summary>
    internal async Task SaveRequestAsync(Guid userId, string firstName, string lastName, CancellationToken ct)
    {
        await repo.ReplaceLegalNameReviewAsync(NewReview(userId, fixAsked: false, firstName.Trim(), lastName.Trim()), ct);
        await AuditAsync(UsersAuditActions.LegalNameChangeRequested, userId, "Asked for a legal name change", userId);
    }

    /// <summary>Whether the caller may review legal names.</summary>
    public Task<bool> CanReviewAsync(CancellationToken ct = default) => usersCaller.IsNameReviewerAsync(ct);

    /// <summary>Unlocks the name and tells the person. False when they were already asked or have no name to fix.</summary>
    public async Task<bool> AskForFixAsync(Guid userId, CancellationToken ct = default) =>
        await AskForFixAsync(userId, await usersCaller.RequireNameReviewerAsync(ct), ct);

    // The non-production demo runner supplies its authenticated admin actor.
    internal async Task<bool> AskForFixAsync(Guid userId, Guid reviewerId, CancellationToken ct)
    {
        if (await users.GetUserInfoAsync(userId, ct) is not { IsTombstone: false, HasRequiredNameFields: true } person
            || await repo.GetLegalNameReviewAsync(person.Id, ct) is { FixAsked: true })
            return false;

        await repo.ReplaceLegalNameReviewAsync(
            NewReview(person.Id, fixAsked: true, person.FirstName, person.LastName), ct);
        await AuditAsync(UsersAuditActions.LegalNameFixAsked, person.Id, "Asked to fix their legal name", reviewerId);

        var culture = CultureOf(person);
        if (person.Email is { } address)
        {
            try
            {
                await emailService.SendAsync(
                    emails.LegalNameFix(person.Id, address, person.BurnerName, culture.Name), CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send legal name fix email for user {UserId}", person.Id);
            }
        }

        await NotifyAsync(UsersNotificationSources.LegalNameFixAsked, person,
            "Users_LegalName_FixTitle", "Users_LegalName_FixBody", "/Profile/Me/Edit");
        return true;
    }

    /// <summary>
    /// Approves a change, or marks a fixed name as good. False when the review is gone or the name isn't
    /// <paramref name="shownName"/> any more.
    /// </summary>
    public async Task<bool> ApproveAsync(Guid reviewId, string? shownName, CancellationToken ct = default)
    {
        var reviewerId = await usersCaller.RequireNameReviewerAsync(ct);
        if (await repo.GetLegalNameReviewByIdAsync(reviewId, ct) is not { } review
            || await users.GetUserInfoAsync(review.UserId, ct) is not { } person)
            return false;

        if (review.FixAsked)
        {
            if (!string.Equals(person.FullName, shownName, StringComparison.Ordinal)
                || !await repo.CloseLegalNameReviewAsync(reviewId, applyName: false, ct))
                return false;
            await AuditAsync(UsersAuditActions.LegalNameApproved, person.Id, "Legal name marked as good", reviewerId);
            return true;
        }

        if (!await repo.CloseLegalNameReviewAsync(reviewId, applyName: true, ct))
            return false;
        await AuditAsync(UsersAuditActions.LegalNameApproved, person.Id, "Legal name change approved", reviewerId);
        await NotifyAsync(UsersNotificationSources.LegalNameChangeDecided, person,
            "Users_LegalName_ApprovedTitle", "Users_LegalName_ApprovedBody", "/Profile/Me");
        return true;
    }

    /// <summary>False when the request is gone or was replaced.</summary>
    public async Task<bool> DeclineAsync(Guid reviewId, CancellationToken ct = default)
    {
        var reviewerId = await usersCaller.RequireNameReviewerAsync(ct);
        if (await repo.GetLegalNameReviewByIdAsync(reviewId, ct) is not { FixAsked: false } review
            || await users.GetUserInfoAsync(review.UserId, ct) is not { } person
            || !await repo.CloseLegalNameReviewAsync(reviewId, applyName: false, ct))
            return false;

        await AuditAsync(UsersAuditActions.LegalNameChangeDeclined, person.Id, "Legal name change declined", reviewerId);
        await NotifyAsync(UsersNotificationSources.LegalNameChangeDecided, person,
            "Users_LegalName_DeclinedTitle", "Users_LegalName_DeclinedBody", "/Profile/Me/LegalName");
        return true;
    }

    internal static bool IsName(UserInfo person, string? firstName, string? lastName) =>
        string.Equals(person.FirstName?.Trim(), firstName?.Trim(), StringComparison.Ordinal)
        && string.Equals(person.LastName?.Trim(), lastName?.Trim(), StringComparison.Ordinal);

    private LegalNameReview NewReview(Guid userId, bool fixAsked, string firstName, string lastName) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        FixAsked = fixAsked,
        FirstName = firstName,
        LastName = lastName,
        CreatedAt = clock.GetCurrentInstant(),
    };

    // Never quotes a name: audit rows outlive an erasure.
    private Task AuditAsync(AuditActionDefinition action, Guid userId, string text, Guid actorId) =>
        auditLog.LogAsync(action, AuditSubjectTypes.User, userId, text, actorId);

    private static CultureInfo CultureOf(UserInfo person) => CultureInfo.GetCultureInfo(
        person.PreferredLanguage.IsSupportedCultureCode() ? person.PreferredLanguage : "en");

    // The change is stored by now: finish telling the person whatever happens to the request.
    private async Task NotifyAsync(
        NotificationSourceDefinition source, UserInfo person, string titleKey, string bodyKey, string url)
    {
        try
        {
            var culture = CultureOf(person);
            await notifications.SendAsync(source, NotificationClass.Informational, NotificationPriority.Normal,
                NoticeResources.GetString(titleKey, culture)!, [person.Id],
                body: NoticeResources.GetString(bodyKey, culture),
                actionUrl: url,
                actionLabel: NoticeResources.GetString("Users_Notification_ViewProfile", culture),
                cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to dispatch {Source} notification for user {UserId}", source.Name, person.Id);
        }
    }
}
