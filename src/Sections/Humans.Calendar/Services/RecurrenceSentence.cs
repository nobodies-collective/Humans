using System.Globalization;
using Humans.Base.Extensions;
using Ical.Net;
using Ical.Net.DataTypes;
using Microsoft.Extensions.Localization;
using NodaTime;

namespace Humans.Calendar.Services;

/// <summary>A repeating event in words, "Recurs every Tuesday until 29 Jun 2027". Nobody is shown the rule itself.</summary>
internal static class RecurrenceSentence
{
    internal static string Describe(string rule, LocalDate firstDate, IStringLocalizer<CalendarResource> localizer)
    {
        var pattern = CalendarRecurrenceRules.ParseRecurrenceRule(rule);
        var every = pattern.Interval;
        var sentence = pattern.Frequency switch
        {
            FrequencyType.Daily => every > 1 ? localizer["Calendar_RecursDays", every] : localizer["Calendar_RecursDaily"],
            FrequencyType.Weekly => every > 1
                ? localizer["Calendar_RecursWeeks", every, Weekdays(pattern, firstDate, localizer)]
                : localizer["Calendar_RecursWeekly", Weekdays(pattern, firstDate, localizer)],
            FrequencyType.Monthly => every > 1
                ? localizer["Calendar_RecursMonths", every, DayOfMonth(pattern, firstDate, localizer)]
                : localizer["Calendar_RecursMonthly", DayOfMonth(pattern, firstDate, localizer)],
            FrequencyType.Yearly => localizer["Calendar_RecursYearly"],
            _ => localizer["Calendar_Recurrence"],
        };
        return CalendarRecurrenceRules.LastDate(rule, firstDate) is { } last
            ? localizer["Calendar_RecursUntil", sentence.Value, last.ToDate()].Value
            : sentence.Value;
    }

    private static string Weekdays(RecurrencePattern pattern, LocalDate firstDate, IStringLocalizer<CalendarResource> localizer)
    {
        string[] names = pattern.ByDay.Count == 0
            ? [DayName((DayOfWeek)((int)firstDate.DayOfWeek % 7))]
            // Monday first, as the form lists them.
            : [.. pattern.ByDay.Select(d => d.DayOfWeek).Order(Comparer<DayOfWeek>.Create((a, b) => ((int)a + 6) % 7 - ((int)b + 6) % 7)).Select(DayName)];
        return names.Length == 1
            ? names[0]
            : localizer["Calendar_RecursAnd", string.Join(", ", names[..^1]), names[^1]].Value;
    }

    /// <summary>The form's own wording ("On the second Tuesday"), run into the sentence.</summary>
    private static string DayOfMonth(RecurrencePattern pattern, LocalDate firstDate, IStringLocalizer<CalendarResource> localizer)
    {
        var words = pattern.ByDay is [{ Offset: >= -1 and <= 4 and not 0 } nth]
            ? localizer[nth.Offset < 0 ? "Calendar_RepeatMonthlyNthLast" : string.Create(CultureInfo.InvariantCulture, $"Calendar_RepeatMonthlyNth{nth.Offset}"), DayName(nth.DayOfWeek)].Value
            : localizer["Calendar_RepeatMonthlyDay", pattern.ByMonthDay is [var day] ? day : firstDate.Day].Value;
        return char.ToLower(words[0], CultureInfo.CurrentUICulture) + words[1..];
    }

    private static string DayName(DayOfWeek day) => CultureInfo.CurrentUICulture.DateTimeFormat.GetDayName(day);
}
