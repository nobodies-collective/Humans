using Humans.Base.Demo;
using Humans.Calendar.Services.Dtos;
using Humans.Teams.Contracts;
using NodaTime;

namespace Humans.Calendar.Services.Demo;

internal sealed class CalendarDemoStory(ICalendarService calendar, IClock clock) : IDemoStory
{
    private const string KeyPrefix = "calendar:series:";

    public DemoStoryKey Key => new("calendar");
    public IReadOnlyList<DemoStoryKey> After => [TeamsDemo.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var teams = await world.MadeAsync(TeamsDemo.TeamKeyPrefix, ct);
        if (!teams.TryGetValue(TeamsDemo.Teams[0].Key, out var teamId))
        {
            world.Report("calendar: no demo Gate team, so no demo series.");
            return;
        }

        var date = clock.GetCurrentInstant().InUtc().Date.PlusDays(1);
        var start = date.At(new LocalTime(18, 0)).InUtc().ToInstant();
        foreach (var (key, dto) in new[]
                 {
                     ("weekly", new CreateCalendarEventDto("Demo weekly planning",
                         "An invented recurring team meeting.", "Demo meeting space", null, teamId,
                         start, start + Duration.FromHours(1), false, "FREQ=WEEKLY", "UTC")),
                     ("monthly", new CreateCalendarEventDto("Demo monthly community day",
                         "An invented all-day gathering.", "Demo common space", null, teamId,
                         null, null, true, "FREQ=MONTHLY", null, date, date.PlusDays(1))),
                 })
        {
            await world.EnsureAsync($"{KeyPrefix}{key}",
                async (id, token) => await calendar.GetEventInfoAsync(id, token) is not null,
                async (id, token) =>
                {
                    var result = await calendar.CreateEventWithResultAsync(dto, world.ActorUserId, id, token);
                    if (!result.Succeeded)
                        throw new InvalidOperationException($"Could not create demo calendar series: {result.ErrorMessage}");
                    return result.Event!.Id;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, id) in await world.MadeAsync(KeyPrefix, ct))
        {
            await calendar.DeleteEventAsync(id, world.ActorUserId, ct);
            await world.MarkRetiredAsync(key, ct);
        }
    }
}
