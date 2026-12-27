using Humans.Base.Interfaces;
using Humans.Events.Models;
using Humans.Events.Services;
using Humans.Settings.Contracts;
using Microsoft.AspNetCore.Mvc;
using NodaTime;
using static Humans.Events.Helpers.EventsTimeHelpers;

namespace Humans.Events.ViewComponents;

/// <summary>The tab requires <c>EventsPolicies.Manage</c>, and shows while Events is closed so it can be opened.</summary>
internal sealed class EventGuideSettingsTabViewComponent(
    IEventManagement guide,
    ISettingsService settingsService,
    IOrgTimeZone orgTimeZone,
    IClock clock) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var window = await guide.GetSectionWindowAsync();
        return View(new EventGuideSettingsTabViewModel(await GuideAsync(), new EventsSectionViewModel
        {
            OpensAt = window.OpensAt?.InZone(orgTimeZone.Zone).LocalDateTime,
            ClosesAt = window.ClosesAt?.InZone(orgTimeZone.Zone).LocalDateTime,
            Override = window.Override,
            State = window.StateAt(clock.GetCurrentInstant()),
        }));
    }

    private async Task<GuideSettingsViewModel> GuideAsync()
    {
        var existing = await guide.GetGuideSettingsAsync();
        var active = settingsService.GetActiveEventSettings();
        IReadOnlyList<EventSettingsInfo> eventSettingsOptions = active is null ? [] : [active];

        if (existing == null)
        {
            return new GuideSettingsViewModel
            {
                AvailableEventSettings = eventSettingsOptions,
                MaxPrintSlots = 100,
            };
        }

        var eventSettings = await settingsService.GetEventSettingsByIdAsync(existing.EventSettingsId);
        var tz = eventSettings?.TimeZone;
        return new GuideSettingsViewModel
        {
            Id = existing.Id,
            EventSettingsId = existing.EventSettingsId,
            SubmissionOpenAt = ToLocalDateTime(existing.SubmissionWindow.OpensAt!.Value, tz),
            SubmissionCloseAt = ToLocalDateTime(existing.SubmissionWindow.ClosesAt!.Value, tz),
            SubmissionOverride = existing.SubmissionWindow.Override,
            SubmissionState = existing.SubmissionWindow.StateAt(clock.GetCurrentInstant()),
            GuidePublishAt = ToLocalDateTime(existing.GuidePublishAt, tz),
            MaxPrintSlots = existing.MaxPrintSlots,
            AvailableEventSettings = eventSettingsOptions,
            TimeZoneId = eventSettings?.TimeZoneId,
        };
    }
}
