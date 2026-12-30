using Humans.Base.Extensions;
using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using NodaTime;

namespace Humans.DemoData.Settings;

/// <summary>What the founder changed on the settings page over two years, besides the events themselves.</summary>
internal static class SettingsScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        new(-645, "The founder sets how long records are kept", async world =>
            await (await FounderAsync(world)).SubmitAsync("/Settings", "form[action$='/Settings/Admin/Retention']", ("days", "730"))),

        // Until the next event is made active, so nobody is asked to buy a ticket for something that is over.
        new(-338, "Last year's season ends", async world => await (await FounderAsync(world)).SubmitAsync(
            $"/Settings?event={world.Cast.Id(EventScenes.LastYear)}", "form[action='/Settings/Admin']", ("IsOffSeason", "true"))),

        new(-60, "The founder sets general admission", async world => await (await FounderAsync(world)).SubmitAsync(
            $"/Settings?event={world.Cast.Id(EventScenes.ThisYear)}", "form[action='/Gate/Admin']",
            ("generalEntryOpensAtUtc", world.At(0, new LocalTime(12, 0)).ToIso8601()))),
    ];

    private static Task<Browser> FounderAsync(World world) => world.BrowseAsync(world.Cast[NamedPeople.Founder]);
}
