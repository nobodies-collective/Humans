using System.ComponentModel;
using Humans.Base.Extensions;
using Humans.Base.Interfaces;
using Humans.Calendar.Services;
using JetBrains.Annotations;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using NodaTime;

namespace Humans.Calendar.Mcp;

/// <summary>
/// Everything on the caller's calendar, one item per date. Times are ISO text: the MCP library's serializer does not
/// know NodaTime.
/// </summary>
[McpServerToolType]
[Authorize]
internal sealed class MyCalendarTool(ICalFeedService feed, IOrgTimeZone orgTimeZone, IClock clock)
{
    private const int MaxDays = 90;

    [McpServerTool(Name = "my_calendar", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Your own calendar from now on: shifts, favourites, public events, and your teams' and workgroups' events.")]
    public async Task<IReadOnlyList<CalendarItem>> ListAsync(
        RequestContext<CallToolRequestParams> context,
        [Description("Days ahead, 1 to 90. Default 14.")] int days = 14,
        CancellationToken ct = default)
    {
        var userId = context.User?.GetUserId() ?? throw new InvalidOperationException("The signed-in caller has no user id.");
        var now = clock.GetCurrentInstant();
        var until = now + Duration.FromDays(Math.Clamp(days, 1, MaxDays));

        return [.. (await feed.GetOccurrencesAsync(userId, now, until, orgTimeZone.Zone, ct: ct))
            .OrderBy(o => o.OccurrenceStartUtc ?? orgTimeZone.Zone.AtStartOfDay(o.StartDate!.Value).ToInstant())
            .Select(o => new CalendarItem(
                o.Title,
                string.IsNullOrEmpty(o.OwningTeamName) ? o.Source : o.OwningTeamName,
                o.StartDate?.ToInvariantDate() ?? o.OccurrenceStartUtc!.Value.ToIso8601(),
                o.IsAllDay
                    ? CalendarService.AllDayInclusiveEndDate(o.EndDateExclusive!.Value).ToInvariantDate()
                    : (o.OccurrenceEndUtc ?? o.OccurrenceStartUtc!.Value).ToIso8601(),
                o.Location,
                o.LocationUrl,
                o.IsContributed() ? o.Url : $"/Calendar/Event/{o.EventId}"))];
    }
}

[UsedImplicitly(ImplicitUseKindFlags.Access, ImplicitUseTargetFlags.WithMembers)]
internal sealed record CalendarItem(
    string Title, string From, string Start, string End, string? Location, string? MeetingUrl, string? Link);
