using System.Text;
using Humans.CityPlanning.Services;
using Humans.Containers.Contracts;
using Humans.DemoData.Barrios;
using Humans.DemoData.Events;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.DemoData.Map;

/// <summary>
/// The map of the site: its boundary and shared places, the barrios that draw themselves on it, and the containers that
/// have to stand somewhere.
/// </summary>
internal static class MapScenes
{
    public static readonly IReadOnlyList<Scene> All =
    [
        .. MapPlans.Containers.Select((box, i) => new Scene(box.Bought, "Containers go on the list", world => ListAsync(world, box, i))),
        .. MapPlans.Containers.Where(box => box is { IsBarrio: true, Number: not null })
            .Select(box => new Scene(box.Bought + 3, "Barrio containers get a number", world => NumberAsync(world, box))),

        new(-104, "The site gets its boundary", world => AsMapMakerAsync(world, async (map, me) =>
        {
            Accepted(await map.UpdateLimitZoneFromUploadAsync(File("boundary-v1.geojson", Site.Boundary(withSound: false)), me), "take the boundary");
            Accepted(await map.UpdateOfficialZonesFromUploadAsync(File("places-v1.geojson", Site.SharedPlaces(4)), me), "take the shared places");
        })),
        new(-93, "The map gets sound zones", world => AsMapMakerAsync(world, async (map, me) =>
        {
            Accepted(await map.UpdateLimitZoneFromUploadAsync(File("boundary-with-sound.geojson", Site.Boundary(withSound: true)), me), "take the sound zones");
            Accepted(await map.UpdateOfficialZonesFromUploadAsync(File("places-v2.geojson", Site.SharedPlaces()), me), "take the shared places");
            Accepted(await map.UpdatePlacementScheduleAsync(-84, -45, -30, placementOverride: null, me), "take the dates");
        })),
        .. MapPlans.Plots.Select(plot => new Scene(plot.Day, "Barrios draw themselves on the map", world => DrawAsync(world, plot)) { Time = new LocalTime(19, 0) }),
        new(-72, "The map admin puts a barrio back", PutBackAsync),

        new(-79, "Containers can be placed", world => AsMapMakerAsync(world, (map, me) => map.OpenContainerPlacementAsync(me))),
        .. MapPlans.Containers.Where(box => box.Place is not null)
            .Select((box, i) => new Scene(-78 + i % 6, "Containers get a place", world => PlaceAsync(world, box, i)) { Time = new LocalTime(17, 0) }),
    ];

    private static async Task DrawAsync(World world, Plot plot)
    {
        var barrio = BarrioPlans.Of(plot.Barrio);
        var season = await BarrioScenes.SeasonAsync(world, barrio, EventScenes.ThisYear);
        var edge = plot.Edge;
        await world.AsAsync(plot.Note is null ? BarrioScenes.LeadOf(world, barrio) : world.Cast[NamedPeople.MapMaker], async services =>
        {
            var saved = await services.GetRequiredService<CityPlanningService>()
                .SaveCampPolygonAsync(season.Id, Site.Shape(edge, new { }), Site.Area(edge), plot.Note);
            World.Require(saved.Refusal is null, $"{barrio.Name} could not draw itself: {saved.Refusal}");
        });
    }

    private static async Task PutBackAsync(World world)
    {
        var season = await BarrioScenes.SeasonAsync(world, BarrioPlans.Of(MapPlans.PutBack), EventScenes.ThisYear);
        await AsMapMakerAsync(world, async (map, _) =>
        {
            var before = (await map.GetCampPolygonHistoryAsync(season.Id))[1];
            var saved = await map.RestoreCampPolygonVersionAsync(season.Id, before.Id);
            World.Require(saved is { Refusal: null }, $"{season.Name} could not be put back.");
        });
    }

    /// <summary>A barrio's lead lists its own; the map admin lists the association's, with the number painted on it.</summary>
    private static Task ListAsync(World world, ContainerPlan box, int number) =>
        world.AsAsync(box.IsBarrio ? BarrioScenes.LeadOf(world, BarrioPlans.Of(box.Owner)) : world.Cast[NamedPeople.MapMaker], async services =>
        {
            var pictures = Enumerable.Range(0, box.Pictures).Select(i => Picture(ContainerPicture.Draw(number, i), $"container-{i + 1}.jpg"));
            var made = await services.GetRequiredService<IContainerService>().CreateAsync(
                new ContainerData(box.IsBarrio ? world.Cast.Id(box.Owner) : null, box.Name, box.About, [.. pictures])
                {
                    Inventory = box.IsBarrio ? null : new InventoryEdit(world.Cast.Id(box.Owner), box.Number),
                });
            world.Cast.Add(KeyOf(box), Accepted(made, box).Id);
        });

    private static Task NumberAsync(World world, ContainerPlan box) => world.AsAsync(world.Cast[NamedPeople.MapMaker], async services =>
        Accepted(await services.GetRequiredService<IContainerService>().UpdateAsync(world.Cast.Id(KeyOf(box)),
            new ContainerData(world.Cast.Id(box.Owner), box.Name, box.About) { Inventory = new InventoryEdit(DepartmentId: null, box.Number) }), box));

    private static Task PlaceAsync(World world, ContainerPlan box, int number) =>
        world.AsAsync(box.IsBarrio ? BarrioScenes.LeadOf(world, BarrioPlans.Of(box.Owner)) : world.Cast[NamedPeople.MapMaker], async services =>
        {
            var containers = services.GetRequiredService<IContainerService>();
            var (id, evt, (middle, doors)) = (world.Cast.Id(KeyOf(box)), world.Cast.Id(EventScenes.ThisYear), box.Place!.Value);
            Accepted(await containers.SavePlacementAsync(id, evt, Site.Shape(Outline(middle, doors), new
            {
                center_lng = Site.Position(middle)[0],
                center_lat = Site.Position(middle)[1],
                rotation_degrees = doors,
            })), box);
            if (box.Note is not null)
            {
                Accepted(await containers.UpdatePlacementNotesAsync(id, evt, box.Note,
                    box.HasSpotPicture ? Picture(ContainerPicture.DrawSpot(number), "the-spot.jpg") : null, removeImage: false), box);
            }
        });

    /// <summary>Six metres by two and a half, with an arrow at the doors: the shape the map page draws.</summary>
    private static Spot[] Outline(Spot middle, double doors)
    {
        Spot[] edge = [new(-3, 1.2), new(-3, -1.2), new(3, -1.2), new(3, -0.6), new(4.2, 0), new(3, 0.6), new(3, 1.2)];
        return [.. edge.Select(spot => spot.Turn(doors, middle))];
    }

    private static Task AsMapMakerAsync(World world, Func<CityPlanningService, Guid, Task> act)
    {
        var me = world.Cast[NamedPeople.MapMaker];
        return world.AsAsync(me, services => act(services.GetRequiredService<CityPlanningService>(), me.Id));
    }

    private static string KeyOf(ContainerPlan box) => $"container:{box.Name}";

    private static ContainerImageUpload Picture(byte[] picture, string name) =>
        new(new MemoryStream(picture), "image/jpeg", name, picture.Length);

    private static FormFile File(string name, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name);
    }

    private static void Accepted(CityPlanningUpdateResult result, string what) =>
        World.Require(result.Success, $"The map could not {what}: {result.ErrorKey}");

    private static T Accepted<T>(ContainerMutationResult<T> result, ContainerPlan box) where T : class =>
        result.Value ?? throw new InvalidOperationException($"The container {box.Name} was refused: {result.ErrorKey}");
}
