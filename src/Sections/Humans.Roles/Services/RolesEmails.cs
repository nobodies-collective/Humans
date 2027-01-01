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
/// The emails about stepping down and getting a role. Pure: no I/O. Copy renders in the recipient's culture inside a
/// <see cref="CultureScope"/> (src/Sections/Humans.Email/Docs/Email.md#concepts).
/// </summary>
internal sealed class RolesEmails(
    IOptions<EmailSettings> settings,
    IStringLocalizer<RolesResource> localizer,
    ILogger<RolesEmails> logger)
{
    private readonly string _baseUrl = settings.Value.BaseUrl;

    public EmailMessage SteppingDown(
        EmailTo to, string leaving, string role, string owner, LocalDate lastDay, string rolePath, string? suggested)
    {
        using var scope = new CultureScope(to.Culture, logger);
        var body = localizer["Roles_Email_SteppingDown_Body", Html(leaving), Html(role), Html(owner), lastDay.ToDate(), $"{_baseUrl}{rolePath}"].Value;
        if (suggested is not null)
            body += localizer["Roles_Email_SteppingDown_Suggested", Html(suggested)].Value;
        return Build(to, "role_stepping_down", localizer["Roles_Email_SteppingDown_Subject", leaving, role, owner].Value, body);
    }

    public EmailMessage NewRole(EmailTo to, string role, string owner, string rolePath)
    {
        using var scope = new CultureScope(to.Culture, logger);
        return Build(to, "role_new", localizer["Roles_Email_NewRole_Subject", role, owner].Value,
            localizer["Roles_Email_NewRole_Body", Html(role), Html(owner), $"{_baseUrl}{rolePath}"].Value);
    }

    private EmailMessage Build(EmailTo to, string template, string subject, string body) => new(
        to.Email, to.Name, to.UserId, subject, localizer["Roles_Email_Greeting", Html(to.Name)].Value + body,
        template, MessageCategory.TeamUpdates, Culture: CultureInfo.CurrentUICulture.Name);

    private static string Html(string text) => WebUtility.HtmlEncode(text);
}

internal sealed record EmailTo(Guid UserId, string Email, string Name, string? Culture);
