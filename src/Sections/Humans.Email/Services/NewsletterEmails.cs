using System.Net;
using Humans.Base.Extensions;
using Humans.Email.Contracts;
using Microsoft.Extensions.Localization;

namespace Humans.Email.Services;

internal sealed class NewsletterEmails(IStringLocalizer<EmailResource> localizer, ILogger<NewsletterEmails> logger)
{
    /// <summary>System category: it must reach an address whose Marketing is still off.</summary>
    public EmailMessage ConfirmSignup(Guid? userId, string toEmail, string name, string url, string? culture)
    {
        using var scope = new CultureScope(culture, logger);
        return new EmailMessage(
            toEmail, name, userId,
            localizer["Email_NewsletterConfirm_Subject"].Value,
            localizer["Email_NewsletterConfirm_Body", WebUtility.HtmlEncode(name), url],
            "newsletter_signup_confirm", MessageCategory.System, Culture: culture, Urgent: true);
    }
}

internal sealed class NewsletterEmailPreviews(NewsletterEmails emails) : IEmailPreviewContributor
{
    public IReadOnlyList<EmailPreviewSample> Samples(EmailPreviewPersona persona) =>
    [
        new EmailPreviewSample("newsletter-signup-confirm", "Newsletter signup confirmation",
            emails.ConfirmSignup(Guid.Empty, persona.Email, persona.Name,
                "https://humans.example/Email/Newsletter/sample", persona.Culture)),
    ];
}
