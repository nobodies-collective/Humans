using System.Globalization;
using System.Net;
using Humans.Base.Configuration;
using Humans.Base.Extensions;
using Humans.Email.Contracts;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Users.Services;

/// <summary>
/// Users' email templates: each returns a ready <see cref="EmailMessage"/> with the routing policy
/// Users chooses, rendered in the recipient's culture. Pure — no I/O.
/// </summary>
internal sealed class UsersEmails(
    IOptions<EmailSettings> settings,
    IStringLocalizer<UsersResource> localizer,
    ILogger<UsersEmails> logger)
{
    private readonly EmailSettings _settings = settings.Value;

    internal const string EmailVerificationTemplate = "email_verification";

    /// <summary>Address-verification link. Always-send (no opt-out category) and urgent.</summary>
    public EmailMessage EmailVerification(Guid userId, string toEmail, string userName, string verificationUrl, bool isConflict = false, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            toEmail, userName, userId,
            localizer["Users_Email_VerifyEmail_Subject"].Value,
            localizer[isConflict ? "Users_Email_EmailVerification_Merge_Body" : "Users_Email_EmailVerification_Body",
                WebUtility.HtmlEncode(userName), WebUtility.HtmlEncode(toEmail), verificationUrl],
            EmailVerificationTemplate, Urgent: true));

    /// <summary>
    /// Sent to every confirmed address of both accounts after a self-service merge, so whoever reads any of
    /// those mailboxes learns of it. Always-send and urgent.
    /// </summary>
    public EmailMessage AccountsMerged(Guid userId, string toEmail, string userName, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            toEmail, userName, userId,
            localizer["Users_Email_AccountsMerged_Subject"].Value,
            localizer["Users_Email_AccountsMerged_Body", WebUtility.HtmlEncode(userName), WebUtility.HtmlEncode(_settings.AdminAddress)],
            "accounts_merged", Urgent: true));

    public EmailMessage AccountDeletionRequested(Guid userId, string userEmail, string userName, Instant deletionDate, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            userEmail, userName, userId,
            localizer["Users_Email_DeletionRequested_Subject"].Value,
            localizer["Users_Email_AccountDeletionRequested_Body", WebUtility.HtmlEncode(userName), deletionDate.InUtc().Date.ToDate(), _settings.BaseUrl],
            "deletion_requested"));

    // The guided flow, not the profile page: it opens on whichever step is missing, names or documents.
    private string FinishSignupUrl => $"{_settings.BaseUrl}/OnboardingWidget";

    public EmailMessage FirstSignupReminder(Guid userId, string userEmail, string userName, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            userEmail, userName, userId,
            localizer["Users_Email_SignupReminderFirst_Subject"].Value,
            localizer["Users_Email_SignupReminderFirst_Body", FinishSignupUrl],
            "signup_reminder_first"));

    public EmailMessage SecondSignupReminder(Guid userId, string userEmail, string userName, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            userEmail, userName, userId,
            localizer["Users_Email_SignupReminderSecond_Subject"].Value,
            localizer["Users_Email_SignupReminderSecond_Body", FinishSignupUrl],
            "signup_reminder_second"));

    /// <summary><paramref name="deletionRequestDate"/> is when the deletion gets scheduled, not the erasure.</summary>
    public EmailMessage FinalSignupWarning(
        Guid userId, string userEmail, string userName, LocalDate deletionRequestDate, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            userEmail, userName, userId,
            localizer["Users_Email_SignupFinalWarning_Subject"].Value,
            localizer["Users_Email_SignupFinalWarning_Body", FinishSignupUrl, deletionRequestDate.ToDate()],
            "signup_final_warning"));

    /// <summary>For an account nobody asked to delete, so it says why.</summary>
    public EmailMessage UnfinishedSignupDeletion(Guid userId, string userEmail, string userName, Instant deletionDate, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            userEmail, userName, userId,
            localizer["Users_Email_UnfinishedSignupDeletion_Subject"].Value,
            localizer["Users_Email_UnfinishedSignupDeletion_Body", deletionDate.InUtc().Date.ToDate(), _settings.BaseUrl],
            "unfinished_signup_deletion"));

    /// <summary>
    /// Erasure confirmation. <c>DoNotPersist</c>: the recipient has just been erased, so an
    /// outbox row would re-create their address and name after Article 17 removed them.
    /// </summary>
    public EmailMessage AccountDeleted(Guid userId, string userEmail, string userName, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            userEmail, userName, userId,
            localizer["Users_Email_AccountDeleted_Subject"].Value,
            localizer["Users_Email_AccountDeleted_Body", WebUtility.HtmlEncode(userName)],
            "account_deleted", DoNotPersist: true));

    public EmailMessage AccessSuspended(Guid userId, string userEmail, string userName, string reason, string? culture = null)
        => Localized(culture, () => new EmailMessage(
            userEmail, userName, userId,
            localizer["Users_Email_AccessSuspended_Subject"].Value,
            localizer["Users_Email_AccessSuspended_Body", WebUtility.HtmlEncode(userName), WebUtility.HtmlEncode(reason), _settings.BaseUrl, _settings.AdminAddress],
            "access_suspended"));

    private EmailMessage Localized(string? culture, Func<EmailMessage> build)
    {
        using (new CultureScope(culture, logger))
        {
            return build() with { Culture = CultureInfo.CurrentUICulture.Name };
        }
    }
}
