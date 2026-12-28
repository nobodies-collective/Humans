using Humans.Notifications.Contracts;
using Microsoft.Extensions.Localization;

namespace Humans.Camps.Services;

/// <summary>
/// One counter per lead rather than a stored notification per request. Read from Camps' in-RAM projection, which
/// Camps drops on its own writes. Counts public seasons of the active event or an event open for registration,
/// once per event.
/// </summary>
internal sealed class CampsNotificationMeters(
    ICampService campService,
    IStringLocalizer<CampsResource> localizer) : INotificationMeterContributor
{
    public async Task<IReadOnlyList<NotificationMeter>> GetMetersAsync(
        Guid viewerId, CancellationToken ct = default)
    {
        var settings = await campService.GetSettingsAsync(ct);
        var eventIds = settings.Events
            .Where(e => e.RegistrationOpen || e.EventSettingsId == settings.ActiveEventSettingsId)
            .Select(e => e.EventSettingsId)
            .Distinct();

        var count = 0;
        foreach (var eventId in eventIds)
        {
            var seasons = (await campService.GetCampsForEventAsync(eventId, ct))
                .SelectMany(camp => camp.Seasons)
                .Where(season => season.IsPublic && season.PendingMembers.Count > 0);
            foreach (var season in seasons)
            {
                // The event read carries only this season.
                var camp = await campService.GetCampByIdAsync(season.CampId, ct);
                if (camp?.LeadsToAlert(season).Contains(viewerId) == true)
                    count += season.PendingMembers.Count;
            }
        }

        if (count == 0)
            return [];

        return
        [
            new NotificationMeter
            {
                Title = count == 1 ? localizer["Camps_Meter_JoinRequest"] : localizer["Camps_Meter_JoinRequests", count],
                Count = count,
                ActionUrl = "/Barrios",
                Audience = localizer["Camps_Meter_AudienceCampLeads"],
                Priority = 3,
            },
        ];
    }
}
