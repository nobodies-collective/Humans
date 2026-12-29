using Humans.Calendar.Contracts;
using Humans.Calendar.Services.Dtos;
using Humans.Teams.Contracts;
using Humans.Base.Configuration;
using Humans.Base.Extensions;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Serialization;
using Humans.Users.Contracts;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Calendar.Services;

/// <summary>
/// What is on a person's calendar. The page, the phone feed and the assistant's tool all read it here, so they agree.
/// </summary>
internal sealed class ICalFeedService(
    IUserService users,
    ICalendarFeedTokenService tokens,
    IEnumerable<ICalendarFeedContributor> contributors,
    ICalendarQueries calendar,
    CalendarFavouriteService favourites,
    ITeamService teams,
    IOptions<EmailSettings> emailSettings,
    ILogger<ICalFeedService> logger) : IICalFeedService
{
    public async Task<IReadOnlyList<CalendarFeedItem>> GetFeedItemsAsync(Guid userId, CancellationToken ct = default) =>
        [.. await FanOutAsync(userId, skipFailures: false, item => new[] { item }, ct), .. (await GetOwnEventsAsync(userId, ct)).Select(ToItem)];

    /// <summary>
    /// What the calendar page shows between two moments. <paramref name="skipFailures"/> logs and leaves out a section
    /// that fails, so it can't take the whole page down; otherwise the failure is thrown.
    /// </summary>
    public async Task<IReadOnlyList<CalendarOccurrence>> GetOccurrencesAsync(
        Guid userId, Instant from, Instant to, DateTimeZone zone, bool skipFailures = false, CancellationToken ct = default)
    {
        var own = await GetOwnEventsAsync(userId, ct);
        var kinds = own.ToDictionary(e => e.Event.Id, e => e.Kinds);
        var matched = CalendarOccurrenceExpander.FilterForWindow(own.Select(e => e.Event), from, to, zone);
        var occurrences = CalendarOccurrenceExpander.Expand(matched, from, to, await GetTeamNamesAsync(ct), zone)
            .Select(o => o with { Kinds = kinds[o.EventId] });

        var contributed = await FanOutAsync(userId, skipFailures, item => CalendarRecurrence
            .Occurrences(item.Start, item.End, item.RecurrenceRule, item.RecurrenceTimezone, from, to)
            .Select(o => ToOccurrence(item, o)), ct);

        return [.. occurrences, .. contributed];
    }

    /// <summary>Why each calendar event is on this person's calendar. An event that isn't on it is not in here.</summary>
    public async Task<IReadOnlyDictionary<Guid, CalendarItemKinds>> GetEventKindsAsync(Guid userId, CancellationToken ct = default) =>
        (await GetOwnEventsAsync(userId, ct)).ToDictionary(e => e.Event.Id, e => e.Kinds);

    /// <summary>
    /// The calendar events this person sees: the public ones, their teams' and their favourites. Being on a sub-team
    /// also brings its department's events.
    /// </summary>
    private async Task<IReadOnlyList<(CalendarEventInfo Event, CalendarItemKinds Kinds)>> GetOwnEventsAsync(Guid userId, CancellationToken ct)
    {
        var teamsById = await teams.GetTeamsAsync(ct);
        var myTeams = (await teams.GetUserTeamMembershipsAsync(userId, ct)).Select(m => m.TeamId).ToHashSet();
        Guid[] departments = [.. myTeams.Select(id => teamsById.GetValueOrDefault(id)?.ParentTeamId).OfType<Guid>()];
        myTeams.UnionWith(departments);
        var favouriteIds = await favourites.GetEventIdsAsync(userId, ct);

        return [.. (await calendar.GetAllEventInfosAsync(ct))
            .Select(e => (Event: e, Kinds:
                (e.IsPublic ? CalendarItemKinds.Public : CalendarItemKinds.None)
                | (myTeams.Contains(e.OwningTeamId) ? CalendarItemKinds.Teams : CalendarItemKinds.None)
                | (favouriteIds.Contains(e.Id) ? CalendarItemKinds.Personal : CalendarItemKinds.None)))
            .Where(e => e.Kinds != CalendarItemKinds.None)];
    }

    private async Task<IReadOnlyDictionary<Guid, string>> GetTeamNamesAsync(CancellationToken ct) =>
        (await teams.GetTeamsAsync(ct)).ToDictionary(t => t.Key, t => t.Value.Name);

    private async Task<IReadOnlyList<T>> FanOutAsync<T>(
        Guid userId, bool skipFailures, Func<CalendarFeedItem, IEnumerable<T>> select, CancellationToken ct)
    {
        var items = new List<T>();
        foreach (var contributor in contributors)
        {
            try
            {
                // Finished before it is added, so a section whose dates can't be worked out is left out whole.
                T[] batch = [.. (await contributor.GetCalendarItemsForUserAsync(userId, ct)).SelectMany(select)];
                items.AddRange(batch);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogError(
                    ex,
                    "Calendar contributor {Contributor} failed for user {UserId}",
                    contributor.GetType().Name,
                    userId);
                // In a feed, a silently missing section would delete the member's commitments from their phone.
                if (!skipFailures) throw;
            }
        }

        return items;
    }

    /// <summary>Null for an unavailable or redirected user, or a wrong token: one 404 for all, so no oracle.</summary>
    public async Task<string?> GetFeedIcsAsync(Guid userId, Guid token, CancellationToken ct = default)
    {
        // The read resolves merges forward; comparing ids keeps a merged user's feed a 404, so an old URL
        // reveals nothing about who absorbed the account.
        var user = await users.GetUserInfoAsync(userId, ct);
        if (user is null || user.Id != userId)
        {
            return null;
        }

        if (await tokens.GetAsync(userId, ct) is not { } stored || stored != token)
        {
            return null;
        }

        using var ownerCulture = new CultureScope(user.PreferredLanguage, logger);
        var items = await FanOutAsync(userId, skipFailures: false, item => new[] { item }, ct);
        var own = await GetOwnEventsAsync(userId, ct);
        var teamNames = await GetTeamNamesAsync(ct);

        var ics = new Ical.Net.Calendar { ProductId = "-//Nobodies Collective//Humans//EN" };
        ics.AddProperty("X-WR-CALNAME", "Nobodies");

        foreach (var item in items.OrderBy(i => i.Start)) AddItem(ics, item);
        foreach (var (ev, _) in own) AddOwnEvent(ics, ev, teamNames.GetValueOrDefault(ev.OwningTeamId));

        return new CalendarSerializer().SerializeToString(ics);
    }

    private void AddItem(Ical.Net.Calendar ics, CalendarFeedItem item)
    {
        var ev = NewEvent(item.Uid, item.Source, item.Summary, item.Description, item.Location, item.LocationUrl, item.Url);
        SetTimes(ics, ev, item.Start, item.End, item.RecurrenceRule is null ? null : item.RecurrenceTimezone, item.RecurrenceRule);
        ics.Events.Add(ev);
    }

    private void AddOwnEvent(Ical.Net.Calendar ics, CalendarEventInfo info, string? teamName)
    {
        var url = EventUrl(info.Id);
        var ev = NewEvent(Uid(info.Id), CalendarOccurrence.CalendarSource, WithTeam(info.Title), info.Description, info.Location, info.LocationUrl, url);
        var zone = info.RecurrenceRule is null ? null : CalendarEventForm.TryResolveZone(info.RecurrenceTimezone);
        if (info.IsAllDay)
        {
            ev.DtStart = Day(info.StartDate!.Value);
            ev.DtEnd = Day(info.EndDateExclusive!.Value);
            if (info.RecurrenceRule is { } rule) ev.RecurrenceRule = CalendarRecurrenceRules.ParseRecurrenceRule(rule);
        }
        else
        {
            SetTimes(ics, ev, info.StartUtc!.Value, info.EndUtc ?? info.StartUtc.Value, info.RecurrenceTimezone, info.RecurrenceRule);
        }
        ics.Events.Add(ev);
        if (info.RecurrenceRule is null) return;

        foreach (var cancelled in info.Exceptions.Where(x => x.IsCancelled))
            ev.ExceptionDates.Add(Original(cancelled.OriginalOccurrenceStartUtc, cancelled.OriginalOccurrenceDate));

        foreach (var o in CalendarOccurrenceExpander.ChangedOccurrences(info))
        {
            var changed = NewEvent(Uid(info.Id), CalendarOccurrence.CalendarSource, WithTeam(o.Title), o.Description, o.Location, o.LocationUrl, url);
            changed.RecurrenceIdentifier = new RecurrenceIdentifier(Original(o.OriginalOccurrenceStartUtc, o.OriginalOccurrenceDate));
            changed.DtStart = o.IsAllDay ? Day(o.StartDate!.Value) : At(o.OccurrenceStartUtc!.Value, zone);
            changed.DtEnd = o.IsAllDay ? Day(o.EndDateExclusive!.Value) : At(o.OccurrenceEndUtc ?? o.OccurrenceStartUtc!.Value, zone);
            ics.Events.Add(changed);
        }

        string WithTeam(string title) => teamName is null ? title : $"{teamName}: {title}";
        // Written the way the series' own start is, or a phone can't match it to the date it replaces.
        CalDateTime Original(Instant? start, LocalDate? date) => date is { } d ? Day(d) : At(start!.Value, zone);
    }

    private CalendarEvent NewEvent(
        string uid, string source, string summary, string? description, string? location, string? locationUrl, string? url)
    {
        var ev = new CalendarEvent
        {
            Uid = uid,
            Summary = summary,
            // Google and Outlook ignore URL and don't link LOCATION, but every client links a URL in DESCRIPTION.
            Description = locationUrl is null
                ? description
                : string.IsNullOrWhiteSpace(description) ? locationUrl : $"{locationUrl}\n\n{description}",
            Location = string.IsNullOrWhiteSpace(location) ? locationUrl : location,
            Categories = [source],
            Url = url is null ? null : new Uri($"{emailSettings.Value.BaseUrl.TrimEnd('/')}/{url.TrimStart('/')}"),
        };
        // Google Calendar draws its Join button from this property; other clients ignore it.
        if (locationUrl is not null) ev.AddProperty("X-GOOGLE-CONFERENCE", locationUrl);
        return ev;
    }

    private static void SetTimes(Ical.Net.Calendar ics, CalendarEvent ev, Instant start, Instant end, string? zoneId, string? rule)
    {
        // A rule repeats in local time, so DTSTART carries the zone; a UTC start would drift an hour across DST.
        var zone = rule is null ? null : CalendarEventForm.TryResolveZone(zoneId);
        ev.DtStart = At(start, zone);
        ev.DtEnd = At(end, zone);
        if (zone is null) return;

        var pattern = CalendarRecurrenceRules.ParseRecurrenceRule(rule!);
        // TZID DTSTART requires UTC UNTIL; retain the rule's local cutoff, including legacy DATE midnight.
        if (pattern.Until is { IsUtc: false } until)
            pattern.Until = new CalDateTime(LocalDateTime.FromDateTime(until.Value)
                .InZoneLeniently(zone).ToInstant().ToDateTimeUtc());
        ev.RecurrenceRule = pattern;
        if (!ics.TimeZones.Any(z => string.Equals(z.TzId, zone.Id, StringComparison.Ordinal))) ics.AddTimeZone(zone.Id);
    }

    // ToDateTimeUtc keeps Kind=Utc so the value gets its Z suffix (Ical.Net version-sensitive; a test guards it).
    private static CalDateTime At(Instant instant, DateTimeZone? zone) => zone is null
        ? new CalDateTime(instant.ToDateTimeUtc())
        : new CalDateTime(instant.InZone(zone).LocalDateTime.ToDateTimeUnspecified(), zone.Id, hasTime: true);

    private static CalDateTime Day(LocalDate date) => new(date.ToDateTimeUnspecified(), hasTime: false);

    private static string Uid(Guid eventId) => $"calendar-event-{eventId}@humans.nobodies.team";

    private static string EventUrl(Guid eventId) => $"/Calendar/Event/{eventId}";

    private static CalendarFeedItem ToItem((CalendarEventInfo Event, CalendarItemKinds Kinds) own)
    {
        var (e, kinds) = own;
        var start = e.StartUtc ?? CalendarOccurrenceExpander.OrganisationZone.AtStartOfDay(e.StartDate!.Value).ToInstant();
        var end = e.IsAllDay ? CalendarOccurrenceExpander.OrganisationZone.AtStartOfDay(e.EndDateExclusive!.Value).ToInstant() : e.EndUtc ?? start;
        return new(Uid(e.Id), CalendarOccurrence.CalendarSource, e.Title, e.Description, start, end, e.Location, EventUrl(e.Id),
            kinds, e.RecurrenceRule, e.RecurrenceTimezone, e.LocationUrl);
    }

    private static CalendarOccurrence ToOccurrence(CalendarFeedItem item, Interval when) => new(
        EventId: Guid.Empty,
        OccurrenceStartUtc: when.Start,
        OccurrenceEndUtc: when.End,
        IsAllDay: false,
        Title: item.Summary,
        Description: item.Description,
        Location: item.Location,
        LocationUrl: item.LocationUrl,
        OwningTeamName: string.Empty,
        IsRecurring: item.RecurrenceRule is not null,
        OriginalOccurrenceStartUtc: item.RecurrenceRule is null ? null : when.Start,
        Source: item.Source,
        Url: item.Url,
        Kinds: item.Kinds);
}
