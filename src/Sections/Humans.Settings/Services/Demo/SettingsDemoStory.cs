using Humans.Base.Demo;
using Humans.Settings.Contracts;
using NodaTime;

namespace Humans.Settings.Services.Demo;

/// <summary>
/// Four inactive events around the active one: last year's, off season, and three still to come. They fill the event
/// list and every screen that lists events, and Tickets' story sells for them. The active event is never touched.
/// A database with events of its own needs none: a sale from before Humans sold tickets belongs to the first event
/// still to end when it started, so an extra event could take another one's orders.
/// </summary>
internal sealed class SettingsDemoStory(ISettingsService settings, IEventDemoWrites writes) : IDemoStory
{
    private const string EventKeyPrefix = "settings:event:";
    private const string NameSuffix = " (demo)";

    /// <summary>The longest build-to-strike window that leaves room for two small events before next year's build.</summary>
    private const int LongestWindowDays = 280;

    public DemoStoryKey Key => new("settings");

    public IReadOnlyList<DemoStoryKey> After => [];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var active = settings.GetActiveEventSettings();
        if (active is null)
        {
            world.Report("settings: no active event, so no events were placed around it. Create one in Settings, then top up.");
            return;
        }

        var events = await settings.GetAllEventSettingsAsync(ct);
        if (IsDemo(active) || events.Any(e => e.Id != active.Id && !IsDemo(e)))
        {
            world.Report("settings: this database has events of its own, so the demo made none.");
            return;
        }
        if (active.StrikeEndOffset - active.BuildStartOffset > LongestWindowDays)
        {
            world.Report($"settings: {active.EventName} runs from build to strike for most of the year, so there is no room for demo events.");
            return;
        }

        foreach (var (slug, evt) in Events(active))
            await world.EnsureAsync($"{EventKeyPrefix}{slug}",
                async (id, token) => await settings.GetEventSettingsByIdAsync(id, token) is not null,
                async (planned, token) =>
                {
                    // Events are never deleted, so a new generation takes over the last one's.
                    var earlier = events.FirstOrDefault(e => string.Equals(e.EventName, evt.EventName, StringComparison.Ordinal));
                    var id = earlier?.Id ?? planned;
                    var result = await writes.SaveEventSettingsAsync(evt with { Id = id }, world.ActorUserId, token);
                    if (!result.Succeeded && earlier is null)
                        throw new InvalidOperationException($"Could not make demo event {evt.EventName}: {result.ErrorMessage}");
                    if (!result.Succeeded)
                        world.Report($"settings: {evt.EventName} keeps its old dates. {result.ErrorMessage}");
                    return id;
                }, ct);
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        var active = settings.GetActiveEventSettings();
        foreach (var (key, id) in await world.MadeAsync(EventKeyPrefix, ct))
            if (id == active?.Id)
                await world.MarkLeftBehindAsync(key, "It is the active event now.", ct);
            else
                await world.MarkRetiredAsync(key, ct);
    }

    private static bool IsDemo(EventSettingsInfo evt) => evt.EventName.EndsWith(NameSuffix, StringComparison.Ordinal);

    private static IEnumerable<(string Slug, EventSettingsInfo Event)> Events(EventSettingsInfo active)
    {
        // 52 weeks, so the gates open on the same weekday.
        var lastYear = active.GateOpeningDate.PlusWeeks(-52);
        var nextYear = active.GateOpeningDate.PlusWeeks(52);
        yield return ("last-year", Big(active, "Last Summer's Fair", lastYear) with { IsOffSeason = true });
        yield return ("autumn", Small(active, "Autumn Embers", active.GateOpeningDate.PlusDays(active.StrikeEndOffset + 35)));
        yield return ("spring", Small(active, "Spring Thaw", nextYear.PlusDays(active.BuildStartOffset - 35)));
        yield return ("next-year", Big(active, "Next Summer's Fair", nextYear));
    }

    /// <summary>The active event's shape, with early entry filled in.</summary>
    private static EventSettingsInfo Big(EventSettingsInfo active, string name, LocalDate gate)
    {
        var earlyEntryStart = Math.Max(active.BuildStartOffset, -14);
        var evt = Inactive(active, name, gate);
        return earlyEntryStart >= 0 ? evt : evt with
        {
            EarlyEntryStartOffset = earlyEntryStart,
            EarlyEntryCapacity = new Dictionary<int, int> { [earlyEntryStart] = 120 },
            BarriosEarlyEntryAllocation = new Dictionary<int, int> { [earlyEntryStart] = 45 },
            EarlyEntryClose = gate.PlusDays(-30).AtStartOfDayInZone(active.TimeZone).ToInstant(),
        };
    }

    /// <summary>A weekend with a short build.</summary>
    private static EventSettingsInfo Small(EventSettingsInfo active, string name, LocalDate gate) =>
        Inactive(active, name, gate) with
        {
            BuildStartOffset = -5,
            EventEndOffset = 2,
            StrikeEndOffset = 4,
            EarlyEntryStartOffset = null,
            EarlyEntryCapacity = new Dictionary<int, int>(),
            BarriosEarlyEntryAllocation = null,
            EarlyEntryClose = null,
        };

    private static EventSettingsInfo Inactive(EventSettingsInfo active, string name, LocalDate gate) => active with
    {
        EventName = name + NameSuffix,
        Year = gate.Year,
        GateOpeningDate = gate,
        Status = EventSettingsStatus.Inactive,
        IsOffSeason = false,
    };
}
