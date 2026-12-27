using Humans.DemoData.Barrios;
using Humans.DemoData.Teams;

namespace Humans.DemoData.Map;

/// <summary>
/// Where a barrio puts itself: <paramref name="Wide"/> by <paramref name="Deep"/> metres, facing the plaza.
/// </summary>
internal sealed record Plot(int Day, string Barrio, double Distance, double Bearing, double Wide, double Deep)
{
    /// <summary>A tent without corners. It is <see cref="Wide"/> across.</summary>
    public bool IsRound { get; init; }

    /// <summary>Metres cut off a corner, for a tree or a neighbour.</summary>
    public double Notch { get; init; }

    /// <summary>What the map admin wrote. Empty when the barrio drew it, because leads can't leave a note.</summary>
    public string? Note { get; init; }

    public Spot[] Edge
    {
        get
        {
            var (wide, deep, middle) = (Wide / 2, Deep / 2, Spot.At(Distance, Bearing));
            Spot[] edge = IsRound ? Site.Round(wide)
                : Notch > 0 ? [new(-wide, -deep), new(wide, -deep), new(wide, deep - Notch), new(wide - Notch, deep - Notch), new(wide - Notch, deep), new(-wide, deep)]
                : [new(-wide, -deep), new(wide, -deep), new(wide, deep), new(-wide, deep)];
            return [.. edge.Select(spot => spot.Turn(Bearing, middle))];
        }
    }
}

/// <summary>
/// One container. <paramref name="Owner"/> is a team or a barrio; <paramref name="Bought"/> is the day it was put on the
/// list.
/// </summary>
internal sealed record ContainerPlan(string Name, string Owner, int Bought, string? About, int Pictures)
{
    public string? Number { get; init; }

    /// <summary>Its middle, and which way the doors face: 0 is east, clockwise. Null while nobody knows where it goes.</summary>
    public (Spot Middle, double Doors)? Place { get; init; }

    public string? Note { get; init; }

    /// <summary>There is a picture of the exact spot too.</summary>
    public bool HasSpotPicture { get; init; }

    public bool IsBarrio => Owner.StartsWith("barrio:", StringComparison.Ordinal);
}

internal static class MapPlans
{
    /// <summary>The map admin has put this barrio back where it was the day before.</summary>
    public const string PutBack = "barrio:casa-queerida";

    /// <summary>
    /// Every barrio's placements in order. Not all of them fit yet: one sticks out of the site, two overlap, one drew
    /// itself twice too big and one is quiet in a loud place. The rest of the barrios haven't placed themselves.
    /// </summary>
    public static readonly IReadOnlyList<Plot> Plots =
    [
        new(-84, BarrioPlans.Loud, 262, 275, 50, 44),
        new(-84, BarrioPlans.Workshop, 98, 268, 36, 28),
        new(-83, BarrioPlans.Siesta, 96, 182, 32, 25) { Notch = 8 },
        new(-83, "barrio:casa-queerida", 120, 250, 38, 32),
        new(-82, BarrioPlans.Tea, 104, 78, 26, 23),
        new(-82, BarrioPlans.Cabaret, 152, 288, 38, 38) { IsRound = true },
        new(-81, BarrioPlans.Family, 160, 101, 38, 27) { Notch = 9 },
        new(-81, "barrio:mala-idea", 226, 249, 42, 36),
        new(-80, "barrio:casa-queerida", 152, 256, 38, 32),
        new(-79, "barrio:desert-otters", 98, 226, 27, 22),
        new(-79, "barrio:kleine-freiheit", 102, 113, 32, 25),
        new(-78, "barrio:polpo", 97, 163, 28, 21),
        new(-77, "barrio:quiet-carriage", 156, 125, 20, 15),
        new(-76, "barrio:casa-queerida", 156, 268, 38, 32),
        new(-76, "barrio:arcadia-pixel", 98, 321, 32, 26),
        new(-75, BarrioPlans.Workshop, 98, 262, 36, 28) { Note = "Two metres south, the fire lane needs the corner" },
        new(-74, "barrio:post", 88, 24, 14, 11),
        new(-73, BarrioPlans.Loud, 309, 275, 50, 44),
    ];

    public static readonly IReadOnlyList<ContainerPlan> Containers =
    [
        new("Hand tools and fixings", TeamPlans.Infrastructure, -590, "Hammers left, screws right, and the big box in the middle is **not** for sitting on.\n\nCount the drills when you close it.", 3)
        {
            Number = "BB01", Place = (new(34, 168), 65), Note = "Doors to the plaza. Leave four metres in front for the forklift.", HasSpotPicture = true,
        },
        new("Shade cloth and poles", TeamPlans.Infrastructure, -590, "Forty rolls of cloth and three hundred poles. Load the poles first.", 2) { Number = "BB02", Place = (new(43, 164), 65) },
        new("Water pipes and taps", TeamPlans.Infrastructure, -500, "Everything between the tank and your mug.", 1) { Number = "BB03", Place = (new(52, 160), 65) },
        new("Cable and distribution boards", TeamPlans.Power, -560, "Nobody opens this one without Power. Really.", 2)
        {
            Number = "BB11", Place = (new(61, 135), 155), Note = "On the hard standing, dry side. The cable drum comes out first.",
        },
        new("Radios, vests and torches", TeamPlans.Production, -470, "Chargers are on the back wall.", 1) { Number = "BB21", Place = (new(28, 141), 245) },
        new("Signs, flags and lost property", TeamPlans.Production, -130, "Bought second-hand in spring. The left door sticks: lift, then pull.", 5) { Place = (new(17, 146), 245) },
        new("Gate", TeamPlans.Gate, -420, "Wristbands, scanners, two folding tables and the good umbrella.", 1)
        {
            Number = "BB31", Place = (new(-92, 262), 335), Note = "Behind the fence, so the queue doesn't lean on it.", HasSpotPicture = true,
        },
        new("Kitchen dry store", TeamPlans.Wellness, -90, null, 0),

        new("Sound and rigging", BarrioPlans.Loud, -520, "Two stacks, cable, and the truss. Heavy end at the doors.", 2) { Number = "BB41", Place = (Spot.At(326, 276), 5), Note = "Doors towards the dance floor." },
        new("Kitchen and bar", BarrioPlans.Loud, -150, "Fridges, tables, forty litres of olive oil.", 1) { Place = (Spot.At(300, 271), 95) },
        new("El bar", "barrio:mala-idea", -480, "La barra, la bola de espejos y once cajas que nadie ha abierto desde 2023.", 1) { Number = "BB43", Place = (Spot.At(236, 246), 60) },
        new("Costumes et scène", BarrioPlans.Cabaret, -510, "La scène en morceaux, les projecteurs, et cent quarante moustaches.", 3) { Number = "BB45", Place = (Spot.At(174, 291), 20) },
        new("El taller", BarrioPlans.Workshop, -500, "Bancos de trabajo, soldadores y todos los tornillos.", 2) { Number = "BB47" },
        new("Speelgoed en zand", BarrioPlans.Family, -160, "Zwembadje, hek, twintig kruiwagens speelgoed.", 1),
        new("Hamaques", BarrioPlans.Siesta, -100, null, 0) { Place = (Spot.At(104, 184), 90) },
        new("El último contenedor", "barrio:ultimo-baile", -455, "Se vende. Está vacío y huele un poco a cumbia.", 1) { Number = "BB39" },
    ];
}
