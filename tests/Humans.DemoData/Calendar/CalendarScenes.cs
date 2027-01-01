using System.Globalization;
using Humans.Calendar.Services;
using Humans.Calendar.Services.Dtos;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NodaTime.Text;

namespace Humans.DemoData.Calendar;

/// <summary>What the teams put in the calendar, and what changes after everybody wrote it down.</summary>
internal static class CalendarScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. CalendarPlans.All.Select(meeting => new Scene(meeting.Made, "Teams put things in the calendar", world => PlanAsync(world, meeting)) { Time = new LocalTime(14, 0) }),
        new(-84, "Something was planned twice", world => world.AsAsync(world.Cast["production-second"], services =>
            services.GetRequiredService<ICalendarService>().DeleteEventAsync(IdOf(world, CalendarPlans.Mistake)))),
        new(-81, "A map evening falls out", world => ChangeMapEveningAsync(world, week: 8, (calendar, id, start) => calendar.CancelOccurrenceAsync(id, start))),
        new(-79, "A map evening moves", world => ChangeMapEveningAsync(world, week: 10, (calendar, id, start) => calendar.OverrideOccurrenceAsync(id, start,
            new OverrideOccurrenceDto(start + Duration.FromHours(1), start + Duration.FromHours(3), "Map evening, at the bar",
                "The Ateneu has a concert. We don't mind.", "Bar del Teatre, Barcelona", OverrideLocationUrl: null)))),
        new(-76, "A meeting starts later", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[NamedPeople.MapMaker]);
            await browser.SubmitAsync($"/Calendar/Event/{IdOf(world, CalendarPlans.Later)}/Edit", "form[action$='/Edit']",
                ("StartTime", "19:00"), ("EndTime", "20:30"));
        }),
        .. new[] { NamedPeople.Founder, NamedPeople.Volunteer, NamedPeople.Keen }.Select((who, i) => new Scene(-90 + i * 5, "People follow the calendar on their phone", async world =>
        {
            var browser = await world.BrowseAsync(world.Cast[who]);
            await browser.SubmitAsync("/Calendar", "form[action='/Calendar/Ical/Create']");
        })),
        new(-83, "Someone wants to come to another team's event", world => world.AsAsync(world.Cast[NamedPeople.Volunteer], async services =>
            World.Require(await services.GetRequiredService<CalendarFavouriteService>().AddAsync(IdOf(world, CalendarPlans.Later)), "The event could not be favourited."))),
    ];

    private static async Task PlanAsync(World world, Meeting meeting)
    {
        var browser = await world.BrowseAsync(world.Cast[meeting.By]);
        var first = meeting.First(world.Gate);
        List<(string, string)> fields =
        [
            ("Title", meeting.Title), ("Description", meeting.About ?? ""), ("Location", meeting.Place ?? ""), ("LocationUrl", meeting.Link ?? ""),
            ("OwningTeamId", $"{world.Cast.Id(meeting.Team)}"), ("StartDate", Date(first)),
            ("IsRecurring", meeting.Repeats is null ? "false" : "true"), ("RecurrenceRule", meeting.Repeats ?? ""),
            ("IsPublic", meeting.IsPublic ? "true" : "false"),
        ];
        if (meeting.Starts is { } starts)
        {
            var ends = first.At(starts).PlusMinutes(meeting.Minutes);
            fields.AddRange([("IsAllDay", "false"), ("StartTime", Time(starts)), ("EndDate", Date(ends.Date)), ("EndTime", Time(ends.TimeOfDay)), ("TimeZoneId", World.Zone.Id)]);
        }
        else
        {
            fields.AddRange([("IsAllDay", "true"), ("EndDate", Date(first.PlusDays(meeting.Days - 1)))]);
        }

        var page = await browser.SubmitAsync("/Calendar/Event/Create", "form[action='/Calendar/Event/Create']", [.. fields]);
        world.Cast.Add(KeyOf(meeting), Guid.Parse(new Uri(page.Url).Segments[^1]));
    }

    private static Task ChangeMapEveningAsync(World world, int week, Func<ICalendarService, Guid, Instant, Task<bool>> change)
    {
        var plan = CalendarPlans.All.Single(m => m.Title is CalendarPlans.MapEvening);
        var start = plan.First(world.Gate).PlusWeeks(week).At(plan.Starts!.Value).InZoneLeniently(World.Zone).ToInstant();
        return world.AsAsync(world.Cast[plan.By], async services => World.Require(
            await change(services.GetRequiredService<ICalendarService>(), IdOf(world, plan.Title), start), "The map evening could not be changed."));
    }

    private static Guid IdOf(World world, string title) => world.Cast.Id(KeyOf(CalendarPlans.All.Single(m => string.Equals(m.Title, title, StringComparison.Ordinal))));

    /// <summary>Two meetings may share a title.</summary>
    private static string KeyOf(Meeting meeting) => string.Create(CultureInfo.InvariantCulture, $"meeting:{meeting.Title}:{meeting.From}");

    private static string Date(LocalDate date) => LocalDatePattern.Iso.Format(date);

    private static string Time(LocalTime time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);
}
