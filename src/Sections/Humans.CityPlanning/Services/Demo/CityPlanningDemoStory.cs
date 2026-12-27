using System.Text.Json;
using Humans.Base.Demo;
using Humans.Camps.Contracts;
using Humans.Settings.Contracts;
using Humans.Users.Contracts;

namespace Humans.CityPlanning.Services.Demo;

internal sealed class CityPlanningDemoStory(
    CityPlanningService planning, ISettingsService events, ICampService camps, IUserService users) : IDemoStory
{
    private const string KeyPrefix = "city-planning:placement:";
    // Spherical area of either rectangle, using the map's Turf earth radius (6371008.8 m).
    private const double AreaSqm = 553.9041474515475;

    public DemoStoryKey Key => new("city-planning");
    public IReadOnlyList<DemoStoryKey> After => [new("camps")];

    public async Task TellAsync(IDemoWorld world, CancellationToken ct)
    {
        var evt = events.GetActiveEventSettings();
        if (evt is null)
        {
            world.Report("city-planning: an active event is required.");
            return;
        }
        var visibleCamps = await camps.GetCampsForEventAsync(evt.Id, ct);
        var made = await world.MadeAsync("camps:camp:", ct);
        var crowd = await world.MadeAsync(DemoCast.HumanKeyPrefix, ct);
        foreach (var (slug, number, west, east) in new[]
                 { ("ember", 11, -0.1377, -0.1374), ("moon", 12, -0.1372, -0.1369) })
        {
            if (!crowd.TryGetValue(DemoCast.HumanKey(number), out var personId)
                || await users.GetUserInfoAsync(personId, ct) is not { IsFake: true } person || person.Id != personId
                || !made.TryGetValue($"camps:camp:{evt.Id:N}:{slug}", out var campId)
                || visibleCamps.FirstOrDefault(c => c.Id == campId) is not { } camp || !camp.IsLead(personId)
                || camp.GetSeasonForEvent(evt.Id) is not { } season)
            {
                world.Report($"city-planning: recorded demo barrio '{slug}' and its unchanged fake lead are required.");
                continue;
            }
            await world.EnsureAsync($"{KeyPrefix}{evt.Id:N}:{slug}",
                (id, token) => planning.ContainsPolygonAsync(id, season.Id, token),
                async (id, token) =>
                {
                    var result = await planning.CreateForDemoAsync(id, season.Id, Rectangle(west, east), AreaSqm,
                        world.ActorUserId, token);
                    if (result.Refusal is not null)
                        throw new InvalidOperationException($"Could not seed demo placement: {result.Refusal}");
                    return id;
                }, ct);
        }
    }

    public async Task RetireAsync(IDemoWorld world, CancellationToken ct)
    {
        foreach (var (key, _) in await world.MadeAsync(KeyPrefix, ct))
            await world.MarkLeftBehindAsync(key, "Placement retained; its removal belongs to normal camp-season deletion.", ct);
    }

    private static string Rectangle(double west, double east)
    {
        double[][][] coordinates =
        [
            [
                [west, 41.6996], [east, 41.6996], [east, 41.6998],
                [west, 41.6998], [west, 41.6996],
            ],
        ];
        return JsonSerializer.Serialize(new { type = "Polygon", coordinates });
    }
}
