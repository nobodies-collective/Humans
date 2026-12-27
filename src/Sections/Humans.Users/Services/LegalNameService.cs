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
/// Locks a legal name once a consent reviewer has cleared the person. After that, changing it needs approval.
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

    public async Task<bool> IsLockedAsync(UserInfo person, CancellationToken ct = default) =>
        person.HasRequiredNameFields
        && (await consent.GetConsentReviewAsync(person.Id, ct)).IsApproved;

    public Task<LegalNameRequest?> GetRequestAsync(Guid userId, CancellationToken ct = default) =>
        repo.GetLegalNameRequestAsync(userId, ct);

    public Task<IReadOnlyList<LegalNameRequest>> GetRequestsAsync(CancellationToken ct = default) =>
        repo.GetLegalNameRequestsAsync(ct);

    /// <summary>Replaces the caller's earlier request. Refused without an error key when their name isn't locked, so they can just edit it.</summary>
    public async Task<ProfileEditResult> RequestChangeAsync(string firstName, string lastName, CancellationToken ct = default)
    {
        var userId = usersCaller.RequireUserId();
        if (await users.GetUserInfoAsync(userId, ct) is not { IsTombstone: false } person || !await IsLockedAsync(person, ct))
            return new(false);
        if (CheckLength(person, firstName, lastName) is { } tooShort)
            return tooShort;

        await SaveRequestAsync(person.Id, firstName, lastName, ct);
        return new(true);
    }

    /// <summary>Unchecked: the demo story calls it for accounts nobody cleared.</summary>
    internal async Task SaveRequestAsync(Guid userId, string firstName, string lastName, CancellationToken ct)
    {
        await repo.ReplaceLegalNameRequestAsync(new LegalNameRequest
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            CreatedAt = clock.GetCurrentInstant(),
        }, ct);
        await AuditAsync(UsersAuditActions.LegalNameChangeRequested, userId, "Asked for a legal name change", userId);
    }

    /// <summary>Whether the caller may review legal names.</summary>
    public Task<bool> CanReviewAsync(CancellationToken ct = default) => usersCaller.IsNameReviewerAsync(ct);

    /// <summary>Tells the person to change their legal name. False when they have none.</summary>
    public async Task<bool> AskForFixAsync(Guid userId, CancellationToken ct = default)
    {
        var reviewerId = await usersCaller.RequireNameReviewerAsync(ct);
        if (await users.GetUserInfoAsync(userId, ct) is not { IsTombstone: false, HasRequiredNameFields: true } person)
            return false;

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
            "Users_LegalName_FixTitle", "Users_LegalName_FixBody", "/Profile/Me/LegalName", "Users_LegalName_Title");
        return true;
    }

    /// <inheritdoc cref="DeclineAsync"/>
    public async Task<bool> ApproveAsync(Guid requestId, CancellationToken ct = default)
    {
        var reviewerId = await usersCaller.RequireNameReviewerAsync(ct);
        if (await repo.GetLegalNameRequestByIdAsync(requestId, ct) is not { } request
            || await users.GetUserInfoAsync(request.UserId, ct) is not { } person
            || !await repo.CloseLegalNameRequestAsync(requestId, applyName: true, ct))
            return false;

        await AuditAsync(UsersAuditActions.LegalNameApproved, person.Id, "Legal name change approved", reviewerId);
        await NotifyAsync(UsersNotificationSources.LegalNameChangeDecided, person,
            "Users_LegalName_ApprovedTitle", "Users_LegalName_ApprovedBody", "/Profile/Me", "Users_Notification_ViewProfile");
        return true;
    }

    /// <summary>False when the request is gone or was replaced.</summary>
    public async Task<bool> DeclineAsync(Guid requestId, CancellationToken ct = default)
    {
        var reviewerId = await usersCaller.RequireNameReviewerAsync(ct);
        if (await repo.GetLegalNameRequestByIdAsync(requestId, ct) is not { } request
            || await users.GetUserInfoAsync(request.UserId, ct) is not { } person
            || !await repo.CloseLegalNameRequestAsync(requestId, applyName: false, ct))
            return false;

        await AuditAsync(UsersAuditActions.LegalNameChangeDeclined, person.Id, "Legal name change declined", reviewerId);
        await NotifyAsync(UsersNotificationSources.LegalNameChangeDecided, person,
            "Users_LegalName_DeclinedTitle", "Users_LegalName_DeclinedBody", "/Profile/Me/LegalName", "Users_LegalName_Title");
        return true;
    }

    internal static bool IsName(UserInfo person, string? firstName, string? lastName) =>
        IsSame(person.FirstName, firstName) && IsSame(person.LastName, lastName);

    /// <summary>
    /// The refusal for a new name that is too short, or null. Only a new name is judged: someone who already has an
    /// initial can still save the rest of the profile.
    /// </summary>
    internal static ProfileEditResult? CheckLength(UserInfo person, string? firstName, string? lastName) =>
        !IsSame(person.FirstName, firstName) && LegalNameRule.IsTooShort(firstName)
            ? new(false, LegalNameRule.TooShortErrorKey, nameof(ProfileSaveRequest.FirstName), "Users_Profile_LegalFirstNames")
        : !IsSame(person.LastName, lastName) && LegalNameRule.IsTooShort(lastName)
            ? new(false, LegalNameRule.TooShortErrorKey, nameof(ProfileSaveRequest.LastName), "Users_Profile_LegalLastNames")
        : null;

    private static bool IsSame(string? stored, string? name) =>
        string.Equals(stored?.Trim(), name?.Trim(), StringComparison.Ordinal);

    // Never quotes a name: audit rows outlive an erasure.
    private Task AuditAsync(AuditActionDefinition action, Guid userId, string text, Guid actorId) =>
        auditLog.LogAsync(action, AuditSubjectTypes.User, userId, text, actorId);

    private static CultureInfo CultureOf(UserInfo person) => CultureInfo.GetCultureInfo(
        person.PreferredLanguage.IsSupportedCultureCode() ? person.PreferredLanguage : "en");

    // The change is stored by now: finish telling the person whatever happens to the request.
    private async Task NotifyAsync(
        NotificationSourceDefinition source, UserInfo person, string titleKey, string bodyKey, string url, string labelKey)
    {
        try
        {
            var culture = CultureOf(person);
            await notifications.SendAsync(source, NotificationClass.Informational, NotificationPriority.Normal,
                NoticeResources.GetString(titleKey, culture)!, [person.Id],
                body: NoticeResources.GetString(bodyKey, culture),
                actionUrl: url,
                actionLabel: NoticeResources.GetString(labelKey, culture),
                cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to dispatch {Source} notification for user {UserId}", source.Name, person.Id);
        }
    }
}
