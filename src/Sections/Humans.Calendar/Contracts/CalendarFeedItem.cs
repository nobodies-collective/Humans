using NodaTime;

namespace Humans.Calendar.Contracts;

/// <summary>One item another section puts on a person's calendar, on the page and in their phone feed.</summary>
/// <remarks>
/// <paramref name="Uid"/> must stay stable across fetches so clients update rather than duplicate,
/// e.g. <c>shift-{signupId}@humans.nobodies.team</c>. <paramref name="Source"/> is the contributing section,
/// emitted as ICS CATEGORIES. <paramref name="Url"/> is app-relative (Calendar resolves it against the public
/// base URL); null when there is no landing page.
/// <paramref name="Kinds"/> is why this person has it, and so which checkbox shows it. A repeating item sets <paramref name="RecurrenceRule"/> (an RFC 5545
/// RRULE, valid per <see cref="CalendarRecurrence.IsValidRule"/>) and the IANA <paramref name="RecurrenceTimezone"/> it
/// repeats in; <paramref name="Start"/>..<paramref name="End"/> is then the first occurrence and Calendar expands the rest.
/// <paramref name="LocationUrl"/> is an absolute http(s) link to where the item happens (e.g. a video call), validated by
/// the contributor.
/// </remarks>
public sealed record CalendarFeedItem(
    string Uid,
    string Source,
    string Summary,
    string? Description,
    Instant Start,
    Instant End,
    string? Location,
    string? Url,
    CalendarItemKinds Kinds,
    string? RecurrenceRule = null,
    string? RecurrenceTimezone = null,
    string? LocationUrl = null);
