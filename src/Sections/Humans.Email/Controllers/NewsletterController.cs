using System.Globalization;
using Humans.Email.Models;
using Humans.Email.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Humans.Base.Controllers;
using Humans.Users.Contracts;
using Microsoft.Extensions.Localization;

namespace Humans.Email.Controllers;

[Route("Email/Newsletter")]
[AllowAnonymous]
internal sealed class NewsletterController(
    IUserService userService,
    INewsletterSignupService signups,
    IStringLocalizer<EmailResource> localizer) : HumansControllerBase(userService)
{
    public const string SignupRateLimitPolicy = "EmailNewsletterSignup";
    public const int SignupPermitsPerMinute = 5;

    [HttpGet("")]
    public IActionResult Index() => View(new NewsletterSignupViewModel());

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(SignupRateLimitPolicy)]
    public async Task<IActionResult> Index(NewsletterSignupViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        // A bot gets the same answer, so it learns nothing.
        if (string.IsNullOrEmpty(model.Website))
        {
            await signups.RequestAsync(
                new NewsletterSignupRequest(model.Email, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName),
                RequestOrigin.Of(HttpContext), ct);
        }

        return RedirectToAction(nameof(Sent));
    }

    [HttpGet("Sent")]
    public IActionResult Sent() => View();

    // From here on, reached from the confirmation email: the token is the credential.
    [HttpGet("{token:minlength(40)}")]
    public async Task<IActionResult> Confirm(string token, CancellationToken ct) =>
        Show(await signups.CheckAsync(token, ct));

    [HttpPost("{token:minlength(40)}")]
    [ValidateAntiForgeryToken]
    [ActionName(nameof(Confirm))]
    public async Task<IActionResult> ConfirmPost(string token, CancellationToken ct)
    {
        var result = await signups.ConfirmAsync(token, RequestOrigin.Of(HttpContext), ct);
        if (result.SignedUp)
            SetSuccess(localizer["Email_NewsletterConfirm_Done"].Value);
        return Show(result);
    }

    private IActionResult Show(NewsletterLinkResult result) => result.Status switch
    {
        NewsletterLinkStatus.Pending => View("Confirm"),
        NewsletterLinkStatus.Expired => View("Expired"),
        NewsletterLinkStatus.Confirmed => RedirectToAction(
            nameof(GuestAccountController.CommunicationPreferences), "GuestAccount",
            new { utoken = result.PreferencesToken }),
        _ => NotFound(),
    };
}
