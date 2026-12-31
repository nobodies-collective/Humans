using AwesomeAssertions;
using Humans.Email.Controllers;
using Humans.Email.Models;
using Humans.Email.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using NSubstitute;

namespace Humans.Email.Tests.Controllers;

public sealed class NewsletterControllerTests
{
    private readonly INewsletterSignupService _signups = Substitute.For<INewsletterSignupService>();
    private readonly NewsletterController _controller;

    public NewsletterControllerTests() =>
        _controller = new NewsletterController(Substitute.For<IUserService>(), _signups, Substitute.For<IStringLocalizer<EmailResource>>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    [HumansFact]
    public async Task Index_Address_RequestsSignup()
    {
        var result = await _controller.Index(new NewsletterSignupViewModel { Email = "sam@example.com" }, default);

        result.Should().BeOfType<RedirectToActionResult>().Which.ActionName.Should().Be("Sent");
        await _signups.Received(1).RequestAsync(
            Arg.Is<NewsletterSignupRequest>(r => r.Email == "sam@example.com"), Arg.Any<RequestOrigin>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Index_HiddenFieldFilled_SendsNothing()
    {
        var result = await _controller.Index(new NewsletterSignupViewModel { Email = "sam@example.com", Website = "spam.example" }, default);

        result.Should().BeOfType<RedirectToActionResult>().Which.ActionName.Should().Be("Sent");
        await _signups.DidNotReceiveWithAnyArgs().RequestAsync(default!, default!, default);
    }
}
