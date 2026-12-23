using AwesomeAssertions;
using Humans.Calendar.Services.Dtos;
using NodaTime;

namespace Humans.Calendar.Tests.Models;

public sealed class CalendarOccurrenceDisplayTests
{
    [HumansFact]
    public void EndLocalDate_MidnightEnd_IsHalfOpen()
    {
        var occurrence = Occurrence(
            Instant.FromUtc(2026, 6, 1, 10, 0),
            Instant.FromUtc(2026, 6, 2, 0, 0));

        occurrence.EndLocalDate(DateTimeZone.Utc).Should().Be(new LocalDate(2026, 6, 1));
        occurrence.ShouldHideTimeLabel(DateTimeZone.Utc).Should().BeFalse();
    }

    // The badge and the hide-the-time decision are not the same question. A 22:00–02:00 event
    // spans two local dates, so its time label would mislead on the second day — but on the
    // first it is emphatically not an all-day event, and 22:00 is the only time it has.
    [HumansFact]
    public void TimeLabelFor_MultiDayFirstDay_ShowsStartTime()
    {
        var madrid = DateTimeZoneProviders.Tzdb["Europe/Madrid"];
        var occurrence = Occurrence(
            Instant.FromUtc(2026, 6, 1, 20, 0),
            Instant.FromUtc(2026, 6, 2, 0, 30));

        occurrence.ShouldHideTimeLabel(madrid).Should().BeTrue();
        occurrence.TimeLabelFor(new LocalDate(2026, 6, 1), madrid)
            .Should().Be(OccurrenceTimeLabel.StartTime);
        occurrence.TimeLabelFor(new LocalDate(2026, 6, 2), madrid)
            .Should().Be(OccurrenceTimeLabel.Continues);
    }

    [HumansFact]
    public void TimeLabelFor_AllDayEvent_SaysAllDay()
    {
        var madrid = DateTimeZoneProviders.Tzdb["Europe/Madrid"];
        var occurrence = AllDayOccurrence(new LocalDate(2026, 6, 1), new LocalDate(2026, 6, 4));

        occurrence.TimeLabelFor(new LocalDate(2026, 6, 1), madrid)
            .Should().Be(OccurrenceTimeLabel.AllDay);
        occurrence.TimeLabelFor(new LocalDate(2026, 6, 3), madrid)
            .Should().Be(OccurrenceTimeLabel.Continues);
    }

    [HumansFact]
    public void TimeLabelFor_SingleDayEvent_ShowsStartTime()
    {
        var madrid = DateTimeZoneProviders.Tzdb["Europe/Madrid"];
        var occurrence = Occurrence(
            Instant.FromUtc(2026, 6, 1, 17, 0),
            Instant.FromUtc(2026, 6, 1, 18, 0));

        occurrence.TimeLabelFor(new LocalDate(2026, 6, 1), madrid)
            .Should().Be(OccurrenceTimeLabel.StartTime);
    }

    [HumansFact]
    public void ShouldHideTimeLabel_TimedSpansDates_IsTrue()
    {
        var occurrence = Occurrence(
            Instant.FromUtc(2026, 6, 1, 21, 0),
            Instant.FromUtc(2026, 6, 2, 1, 0));
        var madrid = DateTimeZoneProviders.Tzdb["Europe/Madrid"];

        occurrence.StartLocalDate(madrid).Should().Be(new LocalDate(2026, 6, 1));
        occurrence.EndLocalDate(madrid).Should().Be(new LocalDate(2026, 6, 2));
        occurrence.ShouldHideTimeLabel(madrid).Should().BeTrue();
    }

    [HumansFact]
    public void EndLocalDate_AllDay_IsInclusiveEndDate()
    {
        var madrid = DateTimeZoneProviders.Tzdb["Europe/Madrid"];
        var occurrence = AllDayOccurrence(new LocalDate(2026, 6, 1), new LocalDate(2026, 6, 4));

        occurrence.StartLocalDate(madrid).Should().Be(new LocalDate(2026, 6, 1));
        occurrence.EndLocalDate(madrid).Should().Be(new LocalDate(2026, 6, 3));
        occurrence.ShouldHideTimeLabel(madrid).Should().BeTrue();
    }

    [HumansFact]
    public void IsCommunityContribution_TrueOnlyForNonCalendarSource()
    {
        var ownEvent = Occurrence(Instant.FromUtc(2026, 6, 1, 10, 0), Instant.FromUtc(2026, 6, 1, 11, 0));
        var contributed = ownEvent with { Source = "Workgroups" };

        ownEvent.IsCommunityContribution().Should().BeFalse();
        contributed.IsCommunityContribution().Should().BeTrue();
    }

    private static CalendarOccurrence AllDayOccurrence(LocalDate start, LocalDate endExclusive) => new(
        EventId: Guid.NewGuid(), OccurrenceStartUtc: null, OccurrenceEndUtc: null,
        IsAllDay: true, Title: "Calendar event", Description: null, Location: null,
        LocationUrl: null, OwningTeamName: "Calendar team", IsRecurring: false,
        OriginalOccurrenceStartUtc: null, StartDate: start, EndDateExclusive: endExclusive);

    private static CalendarOccurrence Occurrence(Instant start, Instant? end) => new(
        EventId: Guid.NewGuid(),
        OccurrenceStartUtc: start,
        OccurrenceEndUtc: end,
        IsAllDay: false,
        Title: "Calendar event",
        Description: null,
        Location: null,
        LocationUrl: null,
        OwningTeamName: "Calendar team",
        IsRecurring: false,
        OriginalOccurrenceStartUtc: null);
}
