using System.Text.Json;
using Humans.Rideshare.Services.Routing;

namespace Humans.DemoData.Host;

/// <summary>
/// Stands in for the service that finds towns and draws routes. It knows the towns people of this demo drive through;
/// its roads bend, but they are not real roads.
/// </summary>
internal sealed class PretendRoads : IRouteProvider
{
    private const int Bends = 24;

    private static readonly Dictionary<string, GeoPoint> Towns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Barcelona airport"] = new(41.2974, 2.0833),
        ["Barcelona"] = new(41.3874, 2.1686),
        ["Berlin"] = new(52.5200, 13.4050),
        ["Bilbao"] = new(43.2630, -2.9350),
        ["Bordeaux"] = new(44.8378, -0.5792),
        ["Brighton"] = new(50.8225, -0.1372),
        ["Burgos"] = new(42.3439, -3.6969),
        ["Córdoba"] = new(37.8882, -4.7794),
        ["Freiburg"] = new(47.9990, 7.8421),
        ["Genova"] = new(44.4056, 8.9463),
        ["Amsterdam"] = new(52.3676, 4.9041),
        ["Lisboa"] = new(38.7223, -9.1393),
        ["Lleida"] = new(41.6176, 0.6200),
        ["London"] = new(51.5072, -0.1276),
        ["Lyon"] = new(45.7640, 4.8357),
        ["Madrid"] = new(40.4168, -3.7038),
        ["Málaga"] = new(36.7213, -4.4214),
        ["Milano"] = new(45.4642, 9.1900),
        ["Montpellier"] = new(43.6108, 3.8767),
        ["Paris"] = new(48.8566, 2.3522),
        ["Perpignan"] = new(42.6887, 2.8948),
        ["Porto"] = new(41.1579, -8.6291),
        ["Salamanca"] = new(40.9701, -5.6635),
        ["Sevilla"] = new(37.3891, -5.9845),
        ["Tarragona"] = new(41.1189, 1.2445),
        ["Teruel"] = new(40.3457, -1.1065),
        ["Toulouse"] = new(43.6047, 1.4442),
        ["Valencia"] = new(39.4699, -0.3763),
        ["Zaragoza"] = new(41.6488, -0.8891),
    };

    public Task<GeoPoint?> GeocodeAsync(string query, CancellationToken ct = default) =>
        Task.FromResult<GeoPoint?>(Towns.TryGetValue(query.Trim(), out var town) ? town : null);

    public Task<string?> GetRouteGeoJsonAsync(IReadOnlyList<GeoPoint> points, CancellationToken ct = default)
    {
        double[][] road = [.. points.Zip(points.Skip(1)).SelectMany(leg => Bend(leg.First, leg.Second)), Position(points[^1])];
        return Task.FromResult<string?>(JsonSerializer.Serialize(new { type = "LineString", coordinates = road }));
    }

    /// <summary>From one town to just before the next, never further off the straight line than a few percent.</summary>
    private static IEnumerable<double[]> Bend(GeoPoint from, GeoPoint to)
    {
        var (north, east) = (to.Latitude - from.Latitude, to.Longitude - from.Longitude);
        return Enumerable.Range(0, Bends).Select(i =>
        {
            var way = i / (double)Bends;
            var off = Math.Sin(way * Math.PI) * (Math.Sin(way * 9 + from.Latitude) * 0.035 + Math.Sin(way * 23 + from.Longitude) * 0.012);
            return Position(new(from.Latitude + north * way + east * off, from.Longitude + east * way - north * off));
        });
    }

    private static double[] Position(GeoPoint point) => [Math.Round(point.Longitude, 5), Math.Round(point.Latitude, 5)];
}
