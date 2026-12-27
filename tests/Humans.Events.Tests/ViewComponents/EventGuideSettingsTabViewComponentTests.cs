using Humans.Base.Models;
using Humans.Events.Services.Dtos;
using AwesomeAssertions;
using Humans.Base.Enums;
using Humans.Base.Interfaces;
using Humans.Events.Models;
using Humans.Events.Services;
using Humans.Events.ViewComponents;
using Humans.Settings.Contracts;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Events.Tests.ViewComponents;

/// <summary>
/// The /Settings#event-guide tab builds the guide-settings form model.
/// </summary>
public sealed class EventGuideSettingsTabViewComponentTests
{
    private readonly IEventManagement _guide = Substitute.For<IEventManagement>();
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();

    private async Task<EventGuideSettingsTabViewModel> InvokeAsync(OpenWindow? section = null)
    {
        _guide.GetSectionWindowAsync(Arg.Any<CancellationToken>()).Returns(section ?? new OpenWindow());
        var zone = Substitute.For<IOrgTimeZone>();
        zone.Zone.Returns(DateTimeZoneProviders.Tzdb["Europe/Madrid"]);
        var result = await new EventGuideSettingsTabViewComponent(_guide, _settings, zone,
            new FakeClock(Instant.FromUtc(2026, 2, 1, 0, 0))).InvokeAsync();
        return (EventGuideSettingsTabViewModel)((ViewViewComponentResult)result).ViewData!.Model!;
    }

    [HumansFact]
    public async Task InvokeAsync_EventsClosed_StillShowsTheSwitch()
    {
        var section = (await InvokeAsync(new OpenWindow(OpensAt: Instant.FromUtc(2026, 3, 1, 11, 0), Override: false))).Section;

        section.State.Should().Be(OpenState.Closed);
        section.Override.Should().BeFalse();
        section.OpensAt.Should().Be(new LocalDateTime(2026, 3, 1, 12, 0));
    }

    [HumansFact]
    public async Task InvokeAsync_NoGuideSettings_ReturnsEmptyForm()
    {
        _guide.GetGuideSettingsAsync(Arg.Any<CancellationToken>()).Returns((EventGuideSettingsView?)null);

        var model = (await InvokeAsync()).Guide;

        model.Id.Should().BeNull();
        model.MaxPrintSlots.Should().Be(100);
        model.AvailableEventSettings.Should().BeEmpty();
    }

    [HumansFact]
    public async Task InvokeAsync_ExistingGuideSettings_MapsIds()
    {
        var settingsId = Guid.NewGuid();
        var existingId = Guid.NewGuid();
        _guide.GetGuideSettingsAsync(Arg.Any<CancellationToken>()).Returns(new EventGuideSettingsView(
            Id: existingId,
            EventSettingsId: settingsId,
            SubmissionWindow: new OpenWindow(Instant.FromUtc(2026, 1, 1, 0, 0), Instant.FromUtc(2026, 6, 1, 0, 0)),
            GuidePublishAt: Instant.FromUtc(2026, 6, 15, 0, 0),
            MaxPrintSlots: 50,
            TimeZoneId: "Europe/Madrid"));
        var edition = new EventSettingsInfo(
            Id: settingsId, EventName: "Test Burn", Year: 2026, TimeZoneId: "Europe/Madrid",
            GateOpeningDate: new LocalDate(2026, 7, 9), BuildStartOffset: -25, EventEndOffset: 6,
            StrikeEndOffset: 9,
            EarlyEntryCapacity: new Dictionary<int, int>(), BarriosEarlyEntryAllocation: null,
            EarlyEntryClose: null, Status: EventSettingsStatus.Active);
        _settings.GetEventSettingsByIdAsync(settingsId, Arg.Any<CancellationToken>()).Returns(edition);
        var active = edition with { Id = Guid.NewGuid() };
        _settings.GetActiveEventSettings().Returns(active);

        var model = (await InvokeAsync()).Guide;

        model.Id.Should().Be(existingId);
        model.EventSettingsId.Should().Be(settingsId);
        model.MaxPrintSlots.Should().Be(50);
        model.SubmissionState.Should().Be(OpenState.Open);
        model.TimeZoneId.Should().Be("Europe/Madrid");
        model.AvailableEventSettings.Should().ContainSingle().Which.Id.Should().Be(active.Id);
    }
}
