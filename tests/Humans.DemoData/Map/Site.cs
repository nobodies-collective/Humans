using System.Runtime.InteropServices;
using System.Text.Json;

namespace Humans.DemoData.Map;

/// <summary>A place on the site: metres east and north of the middle.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct Spot(double East, double North)
{
    /// <summary>From the middle of the site, looking along <paramref name="bearing"/>: 0 is north, 90 is east.</summary>
    public static Spot At(double distance, double bearing) =>
        new(distance * Math.Sin(double.DegreesToRadians(bearing)), distance * Math.Cos(double.DegreesToRadians(bearing)));

    /// <summary>Turned clockwise around the middle, then moved.</summary>
    public Spot Turn(double degrees, Spot to)
    {
        var (sin, cos) = Math.SinCos(double.DegreesToRadians(degrees));
        return new(to.East + East * cos + North * sin, to.North - East * sin + North * cos);
    }
}

/// <summary>
/// The field the event stands on, which is the one the app's map opens at: its boundary with the sound zones, and the
/// places everybody shares. Loud in the west, quiet in the east.
/// </summary>
internal static class Site
{
    private const double MiddleLongitude = -0.13722;
    private const double MiddleLatitude = 41.69993;
    private const double MetresPerDegree = 6371008.8 * Math.PI / 180;

    /// <summary>The boundary is the outside of these. Cars park where no sound zone was drawn.</summary>
    private static readonly (string? Sound, Spot[] Edge)[] SoundZones =
    [
        (null, [new(-418, 297), new(-200, 305), new(-130, 308), new(-70, 285), new(-70, 200), new(-200, 200), new(-417, 200), new(-425, 230)]),
        ("orange_red", [new(-417, 200), new(-200, 200), new(-200, -201), new(-233, -194), new(-370, -157), new(-370, -102), new(-329, -35), new(-329, 38), new(-381, 97), new(-407, 164)]),
        ("yellow_orange", [new(-200, 200), new(-70, 200), new(-70, -222), new(-115, -220), new(-200, -201)]),
        ("green_yellow", [new(-70, 285), new(-12, 263), new(62, 204), new(90, 184), new(90, -228), new(-70, -222), new(-70, 200)]),
        ("blue_green", [new(90, 184), new(132, 153), new(210, 72), new(240, 41), new(240, -224), new(106, -229), new(90, -228)]),
        ("blue", [new(240, 41), new(276, 5), new(376, -39), new(424, -76), new(442, -131), new(424, -198), new(357, -220), new(240, -224)]),
    ];

    private static readonly (string Name, Spot[] Edge)[] Places =
    [
        ("Parking", [new(-404, 286), new(-150, 294), new(-150, 212), new(-404, 208)]),
        ("Gate", [new(-118, 292), new(-78, 277), new(-82, 226), new(-122, 236)]),
        ("Gate road", [new(-104, 232), new(-94, 230), new(-18, 48), new(-29, 44)]),
        ("Plaza", Round(42)),
        ("Production yard", [new(20, 190), new(84, 160), new(66, 116), new(6, 142)]),
        ("Kitchen", [new(-52, 164), new(-18, 178), new(-6, 146), new(-40, 134)]),
        ("Medical and welfare", [new(100, 132), new(136, 108), new(116, 78), new(82, 100)]),
        ("Free camping", [new(256, -10), new(372, -56), new(414, -92), new(426, -134), new(410, -188), new(352, -206), new(256, -208)]),
        ("Art field", [new(-352, -108), new(-236, -108), new(-236, -178), new(-352, -148)]),
        ("Burn", Round(34, new Spot(-10, -192))),
    ];

    public static string Boundary(bool withSound) => Collection(SoundZones.Select(zone =>
        Feature(zone.Edge, withSound && zone.Sound is not null ? new { sound_zone = zone.Sound } : new { })));

    /// <summary>The first <paramref name="count"/> shared places, or all of them.</summary>
    public static string SharedPlaces(int count = int.MaxValue) =>
        Collection(Places.Take(count).Select(place => Feature(place.Edge, new { name = place.Name })));

    /// <summary>What the page's own drawing tool sends.</summary>
    public static string Shape(IReadOnlyList<Spot> edge, object properties) => JsonSerializer.Serialize(Feature(edge, properties));

    public static double[] Position(Spot spot) =>
    [
        Math.Round(MiddleLongitude + spot.East / (MetresPerDegree * Math.Cos(double.DegreesToRadians(MiddleLatitude))), 7),
        Math.Round(MiddleLatitude + spot.North / MetresPerDegree, 7),
    ];

    /// <summary>Square metres inside <paramref name="edge"/>.</summary>
    public static double Area(IReadOnlyList<Spot> edge) => Math.Abs(edge
        .Select((a, i) => (A: a, B: edge[(i + 1) % edge.Count])).Sum(side => side.A.East * side.B.North - side.B.East * side.A.North)) / 2;

    public static Spot[] Round(double radius, Spot around = default) =>
        [.. Enumerable.Range(0, 20).Select(i => Spot.At(radius, i * 18)).Select(spot => new Spot(spot.East + around.East, spot.North + around.North))];

    private static object Feature(IReadOnlyList<Spot> edge, object properties) => new
    {
        type = "Feature",
        properties,
        geometry = new { type = "Polygon", coordinates = new[] { edge.Append(edge[0]).Select(Position).ToArray() } },
    };

    private static string Collection(IEnumerable<object> features) =>
        JsonSerializer.Serialize(new { type = "FeatureCollection", features = features.ToArray() });
}
