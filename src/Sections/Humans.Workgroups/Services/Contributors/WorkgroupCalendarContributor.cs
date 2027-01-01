using Humans.Calendar.Contracts;
using Humans.Workgroups.Domain;

namespace Humans.Workgroups.Services.Contributors;

internal sealed class WorkgroupCalendarContributor(IWorkgroupService workgroups) : ICalendarFeedContributor
{
    private const string SourceName = "Workgroups";

    public async Task<IReadOnlyList<CalendarFeedItem>> GetCalendarItemsForUserAsync(
        Guid userId, CancellationToken ct)
    {
        var register = await workgroups.GetRegisterAsync(ct);

        // A dormant group's meetings are history, not calendar entries.
        return [.. register
            .Where(w => w.Status == WorkgroupStatus.Active)
            .SelectMany(w => w.Meetings
                .Select(m => (Meeting: m, Kinds: KindsFor(w, m, userId)))
                .Where(x => x.Kinds != CalendarItemKinds.None)
                .Select(x => ToItem(w, x.Meeting, x.Kinds)))];
    }

    // A sensitive group's meetings are its members' business, even one marked public.
    private static CalendarItemKinds KindsFor(WorkgroupInfo w, WorkgroupMeetingInfo m, Guid userId) =>
        (w.IsMember(userId) ? CalendarItemKinds.Workgroups : CalendarItemKinds.None)
        | (m.IsPublic && !w.IsSensitive ? CalendarItemKinds.Public : CalendarItemKinds.None);

    private static CalendarFeedItem ToItem(WorkgroupInfo w, WorkgroupMeetingInfo m, CalendarItemKinds kinds) => new(
        $"workgroup-meeting-{m.Id}@humans.nobodies.team",
        SourceName,
        $"{w.Name}: {m.Title}",
        m.Description ?? w.Deliverable,
        m.StartUtc,
        m.EndUtc,
        m.Location,
        $"/Workgroups/{w.Slug}",
        kinds,
        m.RecurrenceRule,
        m.RecurrenceTimezone,
        m.LocationUrl);
}
