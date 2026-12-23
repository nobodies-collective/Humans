using System.Globalization;
using Humans.Audit.Contracts;
using Humans.Base.Extensions;
using Humans.Consent.Contracts;
using Humans.Email.Contracts;
using Humans.Base.Constants;
using Humans.Users.Contracts;
using Humans.Users.Data.Repositories;
using Humans.Users.Jobs;
using NodaTime;

namespace Humans.Users.Services;

/// <summary>
/// Follows up on people who signed up themselves and never finished: two reminders, a final warning, then a normal
/// deletion request. Finished means names filled in and the Volunteers documents signed, once; a later document
/// version never makes somebody unfinished again.
/// </summary>
internal sealed class UnfinishedSignupService(
    IUserRepository repo,
    IUserManagement users,
    IConsentService consents,
    AccountDeletionService deletion,
    IEmailService emailService,
    UsersEmails emailMessages,
    UsersCaller usersCaller,
    IAuditLogService audit,
    IClock clock,
    ILogger<UnfinishedSignupService> logger)
{
    internal const string SettingsAuditSubjectType = "SignupReminderSettings";
    internal const string SettingsRefused =
        "Each number of days must be 1 or more and higher than the one before it.";

    private enum Step
    {
        FirstReminder,
        SecondReminder,
        FinalWarning,
        Deletion,
    }

    public Task<SignupReminderSettings> GetSettingsAsync(CancellationToken ct = default) =>
        repo.GetSignupReminderSettingsAsync(ct);

    /// <summary>The refusal to show, or null when saved.</summary>
    public async Task<string?> SaveSettingsAsync(SignupReminderSettings settings, CancellationToken ct = default)
    {
        var actorId = await usersCaller.RequireUsersAdminAsync(ct);
        // The gaps are what guarantee every warning goes out before a deletion.
        if (settings.FirstReminderDays < 1
            || settings.SecondReminderDays <= settings.FirstReminderDays
            || settings.FinalWarningDays <= settings.SecondReminderDays
            || settings.DeletionDays <= settings.FinalWarningDays)
        {
            logger.LogWarning("Signup reminder settings rejected for actor {ActorId}", actorId);
            return SettingsRefused;
        }

        await repo.SaveSignupReminderSettingsAsync(settings, ct);
        await audit.LogAsync(
            UsersAuditActions.SignupReminderSettingsUpdated, SettingsAuditSubjectType, Guid.Empty,
            string.Create(CultureInfo.InvariantCulture,
                $"Unfinished signups: reminders after {settings.FirstReminderDays} and {settings.SecondReminderDays} days, final warning after {settings.FinalWarningDays}, deletion requested after {settings.DeletionDays}"),
            actorId);
        return null;
    }

    /// <summary>Takes each unfinished signup at most one step further. One failure doesn't stop the others.</summary>
    public async Task FollowUpAsync(CancellationToken ct = default)
    {
        var unfinished = await GetUnfinishedAsync(ct);
        var settings = await repo.GetSignupReminderSettingsAsync(ct);
        var reminders = (await repo.GetSignupRemindersAsync(ct)).ToDictionary(r => r.UserId);
        var today = clock.GetCurrentInstant().InUtc().Date;

        var steps = 0;
        var failures = new List<Exception>();
        foreach (var user in unfinished)
        {
            ct.ThrowIfCancellationRequested();
            if (DueStep(user, reminders.GetValueOrDefault(user.Id), settings, today) is not { } step)
                continue;

            // Somebody who can't be warned is not deleted either.
            if (user.Email is not { } email)
            {
                logger.LogWarning("Unfinished signup of user {UserId} skipped: no verified email address", user.Id);
                continue;
            }

            try
            {
                await TakeStepAsync(user, email, step, settings, today);
                steps++;
            }
            catch (Exception ex)
            {
                failures.Add(ex);
                logger.LogError(ex, "Failed to follow up on the unfinished signup of user {UserId}", user.Id);
            }
        }

        logger.LogInformation("Followed up on {Count} of {Total} unfinished signups", steps, unfinished.Count);
        if (failures.Count > 0)
            throw new AggregateException("Failed to follow up on one or more unfinished signups.", failures);
    }

    private async Task<IReadOnlyList<UserInfo>> GetUnfinishedAsync(CancellationToken ct)
    {
        // A null last sign-in is an account nobody ever used, or one from before sign-ins were recorded: there is
        // no date to count from.
        var candidates = (await users.GetAllUserInfosAsync(ct))
            .Where(u => u.State is UserState.Bare or UserState.Active
                && !u.IsFake && u.ContactSource is null && u.LastSignInAt is not null)
            .ToList();

        var signed = await consents.GetConsentedUsersForTeamAsync(
            candidates.Select(u => u.Id), SystemTeamIds.Volunteers, ct);
        // Consent opens a review the first time everything is signed, and keeps it when a new version comes out.
        var reviews = await consents.GetConsentReviewsAsync(ct);

        return [.. candidates.Where(u =>
            !(u.HasRequiredNameFields && signed.Contains(u.Id))
            && reviews.GetValueOrDefault(u.Id) is null or { Status: null, IsApproved: false })];
    }

    /// <summary>
    /// The next step, when both the sign-in and the previous step are long enough ago. The second condition makes an
    /// old account start at the first reminder and get every warning, spaced as configured.
    /// </summary>
    private static Step? DueStep(
        UserInfo user, SignupReminder? reminder, SignupReminderSettings settings, LocalDate today)
    {
        if (user.LastSignInAt is not { } signedIn)
            return null;
        var last = reminder is not null && reminder.SentAt > signedIn ? reminder : null;

        var (step, days, previousDays) = last?.Stage switch
        {
            null => (Step.FirstReminder, settings.FirstReminderDays, 0),
            SignupReminderStage.First => (Step.SecondReminder, settings.SecondReminderDays, settings.FirstReminderDays),
            SignupReminderStage.Second => (Step.FinalWarning, settings.FinalWarningDays, settings.SecondReminderDays),
            _ => (Step.Deletion, settings.DeletionDays, settings.FinalWarningDays),
        };

        var due = DaysSince(signedIn, today) >= days
            && (last is null || DaysSince(last.SentAt, today) >= days - previousDays);
        return due ? step : null;
    }

    // Whole dates, so a run a few seconds earlier than yesterday's doesn't slip a day.
    private static int DaysSince(Instant then, LocalDate today) =>
        Period.DaysBetween(then.InUtc().Date, today);

    // Not cancellable: a reminder sent but not recorded would be sent again.
    private async Task TakeStepAsync(
        UserInfo user, string email, Step step, SignupReminderSettings settings, LocalDate today)
    {
        if (step == Step.Deletion)
        {
            await deletion.RequestForUnfinishedSignupAsync(user.Id, CancellationToken.None);
            return;
        }

        var culture = user.PreferredLanguage.IsSupportedCultureCode()
            ? user.PreferredLanguage : CultureCatalog.DefaultCultureCode;
        var (stage, message) = step switch
        {
            Step.FirstReminder => (SignupReminderStage.First,
                emailMessages.FirstSignupReminder(user.Id, email, user.BurnerName, culture)),
            Step.SecondReminder => (SignupReminderStage.Second,
                emailMessages.SecondSignupReminder(user.Id, email, user.BurnerName, culture)),
            _ => (SignupReminderStage.FinalWarning,
                emailMessages.FinalSignupWarning(user.Id, email, user.BurnerName,
                    today.PlusDays(settings.DeletionDays - settings.FinalWarningDays), culture)),
        };

        await emailService.SendAsync(message, CancellationToken.None);
        await repo.SetSignupReminderAsync(user.Id, stage, clock.GetCurrentInstant(), CancellationToken.None);
        await audit.LogAsync(
            UsersAuditActions.SignupReminderSent, AuditSubjectTypes.User, user.Id,
            stage switch
            {
                SignupReminderStage.First => "First reminder to finish signing up sent",
                SignupReminderStage.Second => "Second reminder to finish signing up sent",
                _ => "Final warning before deletion of an unfinished signup sent",
            },
            nameof(FollowUpUnfinishedSignupsJob));
    }
}
