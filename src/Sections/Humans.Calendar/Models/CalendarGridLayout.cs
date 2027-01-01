using Humans.Calendar.Services.Dtos;
using NodaTime;

namespace Humans.Calendar.Models;

internal static class CalendarGridLayout
{
    public const int MaxPerCell = 3;
    public const int MaxBannerSlots = 3;

    /// <summary>
    /// Inclusive, with the adjacent-month days padding the first and last weeks. The controller queries this range
    /// and <c>Index.cshtml</c> lays it out, so the padding cells get their events too.
    /// </summary>
    public static (LocalDate GridStart, LocalDate GridEnd) MonthGridBounds(YearMonth month)
    {
        var firstOfMonth = month.OnDayOfMonth(1);
        var lastOfMonth = month.OnDayOfMonth(
            firstOfMonth.Calendar.GetDaysInMonth(month.Year, month.Month));

        return (firstOfMonth.With(DateAdjusters.PreviousOrSame(IsoDayOfWeek.Monday)),
                lastOfMonth.With(DateAdjusters.NextOrSame(IsoDayOfWeek.Sunday)));
    }

    public static WeekLayout BuildWeekLayout(
        LocalDate weekStart,
        IReadOnlyList<CalendarOccurrence> weekOccurrences,
        DateTimeZone zone)
    {
        var multiDay = new List<BannerPlacement>();
        var singleDayByDow = new List<CalendarOccurrence>[7];
        for (var i = 0; i < 7; i++) singleDayByDow[i] = [];

        // Earliest start, then longest, so banners stack deterministically.
        var ordered = weekOccurrences
            .OrderBy(o => o.StartLocalDate(zone))
            .ThenBy(o => o.OccurrenceStartUtc)
            .ThenByDescending(o => o.IsAllDay
                ? Period.Between(o.StartDate!.Value, o.EndDateExclusive!.Value, PeriodUnits.Days).Days * NodaConstants.TicksPerDay
                : (o.OccurrenceEndUtc ?? o.OccurrenceStartUtc!.Value).ToUnixTimeTicks() - o.OccurrenceStartUtc!.Value.ToUnixTimeTicks())
            .ToList();

        // The caller pre-filters to occurrences overlapping the week.
        foreach (var o in ordered)
        {
            var startDate = o.StartLocalDate(zone);
            var endDate = o.EndLocalDate(zone);

            var coversMultipleDays = endDate > startDate;

            if (!coversMultipleDays)
            {
                var dow = Period.Between(weekStart, startDate, PeriodUnits.Days).Days;
                singleDayByDow[dow].Add(o);
                continue;
            }

            var weekEnd = weekStart.PlusDays(6);
            var clipStart = startDate < weekStart ? weekStart : startDate;
            var clipEnd = endDate > weekEnd ? weekEnd : endDate;

            var startDow = Period.Between(weekStart, clipStart, PeriodUnits.Days).Days;
            var endDow = Period.Between(weekStart, clipEnd, PeriodUnits.Days).Days;

            multiDay.Add(new BannerPlacement(
                Occurrence: o,
                StartDow: startDow,
                EndDow: endDow,
                ContinuesFromPreviousWeek: startDate < weekStart,
                ContinuesIntoNextWeek: endDate > weekEnd,
                SlotIndex: 0));
        }

        var placed = new List<BannerPlacement>();
        var occupiedThrough = new int[MaxBannerSlots];
        Array.Fill(occupiedThrough, -1);
        foreach (var banner in multiDay)
        {
            // Banners arrive in start-day order, so only the last end in each slot can block this one.
            var slot = Array.FindIndex(occupiedThrough, end => end < banner.StartDow);
            if (slot >= 0)
            {
                occupiedThrough[slot] = banner.EndDow;
                placed.Add(banner with { SlotIndex = slot });
                continue;
            }

            // No slot left: the banner counts toward each covered day's "+N more".
            for (var day = banner.StartDow; day <= banner.EndDow; day++)
                singleDayByDow[day].Add(banner.Occurrence);
        }

        return new WeekLayout(
            WeekStart: weekStart,
            Banners: placed,
            SingleDayOccurrencesByDow: [.. singleDayByDow.Select(l => (IReadOnlyList<CalendarOccurrence>)l)]);
    }
}

internal sealed record BannerPlacement(
    CalendarOccurrence Occurrence,
    int StartDow,
    int EndDow,
    bool ContinuesFromPreviousWeek,
    bool ContinuesIntoNextWeek,
    int SlotIndex);

internal sealed record WeekLayout(
    LocalDate WeekStart,
    IReadOnlyList<BannerPlacement> Banners,
    IReadOnlyList<IReadOnlyList<CalendarOccurrence>> SingleDayOccurrencesByDow);
