using System.Globalization;
using Humans.Base.Demo;
using Humans.Base.Enums;
using Humans.Settings.Contracts;

namespace Humans.Camps.Services.Demo;

internal sealed class CampsDemoStory(
    ICampSeeding seeding, ICampService camps, ISettingsService settings) : IDemoStory
{
    private const string KeyPrefix = "camps:camp:";

    public DemoStoryKey Key => new("camps");

    public IReadOnlyList<DemoStoryKey> After => [DemoCast.StoryKey];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var activeEvent = settings.GetActiveEventSettings();
        if (activeEvent is null)
        {
            world.Report("camps: no active event, so no demo barrio seasons.");
            return;
        }

        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        foreach (var (slug, name, number) in new[]
                 { ("ember", "Ember Commons", 11), ("moon", "Moon Garden", 12) })
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(number), out var leadId))
                continue;

            var campId = await world.EnsureAsync(
                $"{KeyPrefix}{activeEvent.Id:N}:{slug}",
                async (id, token) => await camps.GetCampByIdAsync(id, token) is not null,
                (planned, token) => seeding.CreateCampForSeedAsync(
                    leadId, string.Create(CultureInfo.InvariantCulture, $"{name} (demo {world.Generation})"),
                    $"demo-{slug}@localhost", "+34 600 000 000", false, 0,
                    BuildSeason(name), activeEvent.Id, token, planned), ct);

            if (number == 12)
            {
                var camp = await camps.GetCampByIdAsync(campId, ct);
                var season = camp?.GetSeasonForEvent(activeEvent.Id);
                if (season?.Status == CampSeasonStatus.Pending)
                    await seeding.ApproveSeasonAsync(season.Id, world.ActorUserId, "Demo barrio", ct);
            }
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, _) in await world.MadeAsync(KeyPrefix, ct))
            await world.MarkLeftBehindAsync(key,
                "Barrio registration retained; deletion requires a signed-in Camps admin.", ct);
    }

    private static CampSeasonData BuildSeason(string name) => new(
        BlurbLong: $"{name} is an invented demo barrio: a shady common space for sharing food and meeting neighbours.",
        BlurbShort: "A shared kitchen and a shady place to meet.",
        Languages: "English, Spanish",
        AcceptingMembers: YesNoMaybe.Yes,
        KidsWelcome: YesNoMaybe.Yes,
        KidsVisiting: KidsVisitingPolicy.DaytimeOnly,
        KidsAreaDescription: null,
        HasPerformanceSpace: PerformanceSpaceStatus.No,
        PerformanceTypes: null,
        Vibes: [],
        AdultPlayspace: AdultPlayspacePolicy.No,
        MemberCount: 20,
        SpaceRequirement: SpaceSize.Sqm600,
        SoundZone: null,
        ElectricalGrid: null);
}
