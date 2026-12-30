using AwesomeAssertions;
using Humans.Settings.Controllers;
using Humans.Settings.Services;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NodaTime;
using NSubstitute;

namespace Humans.Settings.Tests;

public sealed class GateSettingsControllerTests
{
    private readonly ISettingsWriteService _settings = Substitute.For<ISettingsWriteService>();
    private readonly GateSettingsController _controller;

    public GateSettingsControllerTests()
    {
        _controller = new GateSettingsController(_settings, Substitute.For<IUserService>());

        var http = new DefaultHttpContext();
        _controller.ControllerContext = new ControllerContext { HttpContext = http };
        _controller.TempData = new TempDataDictionary(http, Substitute.For<ITempDataProvider>());
    }

    [HumansFact]
    public async Task AdminPost_ValidModel_RedirectsToGateTab()
    {
        var eventId = Guid.NewGuid();
        var opensAt = Instant.FromUtc(2026, 7, 6, 10, 0);
        _settings.SaveGeneralEntryOpeningAsync(eventId, opensAt).Returns(new EventSettingsSaveResult(true));

        var result = await _controller.Save(eventId, "2026-07-06T10:00:00Z");

        result.Should().BeOfType<RedirectResult>().Which.Url.Should().Be($"/Settings?event={eventId}#gate");
        await _settings.Received(1).SaveGeneralEntryOpeningAsync(eventId, opensAt);
    }

    [HumansFact]
    public async Task AdminPost_InvalidInstant_RedirectsWithoutSaving()
    {
        var eventId = Guid.NewGuid();
        var result = await _controller.Save(eventId, "not-an-instant");

        result.Should().BeOfType<RedirectResult>().Which.Url.Should().Be($"/Settings?event={eventId}#gate");
        await _settings.DidNotReceiveWithAnyArgs().SaveGeneralEntryOpeningAsync(default, default);
    }
}
