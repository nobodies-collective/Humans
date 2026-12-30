using System.Globalization;
using System.Net;
using Humans.Base.Configuration;
using Humans.Base.Extensions;
using Humans.Email.Contracts;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Roles.Services;

/// <summary>
/// The emails about stepping down. Pure: no I/O. Copy renders in the recipient's culture inside a
/// <see cref="CultureScope"/> (src/Sections/Humans.Email/Docs/Email.md#concepts).
/// </summary>
internal sealed class RolesEmails(
    IOptions<EmailSettings> settings,
    IStringLocalizer<RolesResource> localizer,
    ILogger<RolesEmails> logger)
{
    private readonly string _baseUrl = settings.Value.BaseUrl;

    public EmailMessage SteppingDown(EmailTo to, string leaving, string role, string owner, LocalDate stopsOn, string rolePath)
    {
        using var scope = new CultureScope(to.Culture, logger);
        return Build(to, "role_stepping_down", localizer["Roles_Email_SteppingDown_Subject", leaving, role, owner].Value,
            localizer["Roles_Email_SteppingDown_Body", Html(leaving), Html(role), Html(owner), stopsOn.ToDate(), $"{_baseUrl}{rolePath}"].Value);
    }

    public EmailMessage NoteReminder(EmailTo to, string role, string owner, Guid stepDownId)
    {
        using var scope = new CultureScope(to.Culture, logger);
        return Build(to, "role_leaving_note_reminder", localizer["Roles_Email_NoteReminder_Subject", role, owner].Value,
            localizer["Roles_Email_NoteReminder_Body", Html(role), Html(owner), LeavingNoteUrl(stepDownId)].Value);
    }

    public EmailMessage TalkToNext(EmailTo to, string role, string owner, Guid stepDownId)
    {
        using var scope = new CultureScope(to.Culture, logger);
        return Build(to, "role_leaving_talk_to_next", localizer["Roles_Email_TalkToNext_Subject", role, owner].Value,
            localizer["Roles_Email_TalkToNext_Body", Html(role), Html(owner), LeavingNoteUrl(stepDownId)].Value);
    }

    public EmailMessage TalkToPrevious(EmailTo to, string previous, string role, string owner, Guid stepDownId)
    {
        using var scope = new CultureScope(to.Culture, logger);
        return Build(to, "role_leaving_talk_to_previous", localizer["Roles_Email_TalkToPrevious_Subject", role, owner].Value,
            localizer["Roles_Email_TalkToPrevious_Body", Html(previous), Html(role), Html(owner), LeavingNoteUrl(stepDownId)].Value);
    }

    private EmailMessage Build(EmailTo to, string template, string subject, string body) => new(
        to.Email, to.Name, to.UserId, subject, localizer["Roles_Email_Greeting", Html(to.Name)].Value + body,
        template, MessageCategory.TeamUpdates, Culture: CultureInfo.CurrentUICulture.Name);

    private string LeavingNoteUrl(Guid stepDownId) => $"{_baseUrl}/Roles/LeavingNote/{stepDownId}";

    private static string Html(string text) => WebUtility.HtmlEncode(text);
}

internal sealed record EmailTo(Guid UserId, string Email, string Name, string? Culture);
