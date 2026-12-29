using Humans.DemoData.People;
using Humans.DemoData.Teams;
using NodaTime;

namespace Humans.DemoData.Calendar;

/// <summary>
/// Something in the calendar. <paramref name="Made"/> is the day it is put there; it happens on the first
/// <see cref="On"/> from day <paramref name="From"/>, or on that day itself.
/// </summary>
internal sealed record Meeting(string Title, string Team, string By, int Made, int From)
{
    public IsoDayOfWeek On { get; init; } = IsoDayOfWeek.None;

    /// <summary>Null for something that lasts whole days.</summary>
    public LocalTime? Starts { get; init; }
    public int Minutes { get; init; } = 60;
    public int Days { get; init; } = 1;
    public string? Repeats { get; init; }
    public string? About { get; init; }
    public string? Place { get; init; }
    public string? Link { get; init; }
    public bool IsPublic { get; init; }

    public LocalDate First(LocalDate gate)
    {
        var from = gate.PlusDays(From);
        return On is IsoDayOfWeek.None || from.DayOfWeek == On ? from : from.Next(On);
    }
}

internal static class CalendarPlans
{
    /// <summary>One evening falls out, and another moves to a bar.</summary>
    public const string MapEvening = "Map evening";

    /// <summary>Was planned twice by accident.</summary>
    public const string Mistake = "Tool Sunday (copy)";

    /// <summary>Starts an hour later than planned.</summary>
    public const string Later = "Barrio leads meet the map";

    public static readonly IReadOnlyList<Meeting> All =
    [
        new("Production call", TeamPlans.Production, "production-lead", -430, -425)
        {
            On = IsoDayOfWeek.Monday, Starts = new(19, 0), Minutes = 75, Repeats = "FREQ=WEEKLY;INTERVAL=2;COUNT=12",
            About = "Every other Monday. **Bring your numbers**, not your opinions about the numbers.\n\nNotes go on the team page the same evening.",
            Place = "Online", Link = "https://meet.example.org/production",
        },
        new("Production call", TeamPlans.Production, "production-lead", -155, -150)
        {
            On = IsoDayOfWeek.Monday, Starts = new(19, 0), Minutes = 75, Repeats = "FREQ=WEEKLY;INTERVAL=2;COUNT=12",
            About = "Every other Monday. **Bring your numbers**, not your opinions about the numbers.\n\nNotes go on the team page the same evening.",
            Place = "Online", Link = "https://meet.example.org/production",
        },
        new(MapEvening, TeamPlans.CityPlanning, NamedPeople.MapMaker, -140, -133)
        {
            On = IsoDayOfWeek.Wednesday, Starts = new(20, 0), Minutes = 90, Repeats = "FREQ=WEEKLY;COUNT=16",
            About = "We open the map and move things. Tea is provided, rulers are not.", Place = "Ateneu, first floor", Link = "https://example.org/map",
        },
        new("Open evening: ask us anything", TeamPlans.SiteOperations, NamedPeople.Chair, -330, -325)
        {
            On = IsoDayOfWeek.Tuesday, Starts = new(19, 30), Minutes = 120, Repeats = "FREQ=MONTHLY;BYDAY=1TU;COUNT=6",
            About = "The first Tuesday of the month. New people first.", Place = "Bar del Teatre, Barcelona", IsPublic = true,
        },
        new("Open evening: ask us anything", TeamPlans.SiteOperations, NamedPeople.Chair, -145, -140)
        {
            On = IsoDayOfWeek.Tuesday, Starts = new(19, 30), Minutes = 120, Repeats = "FREQ=MONTHLY;BYDAY=1TU;COUNT=6",
            About = "The first Tuesday of the month. New people first.", Place = "Bar del Teatre, Barcelona", IsPublic = true,
        },
        new("Birthday of the association", TeamPlans.Wellness, NamedPeople.Founder, -500, -479) { About = "There is cake. There is always cake.", IsPublic = true },
        new("Birthday of the association", TeamPlans.Wellness, NamedPeople.Founder, -135, -114) { About = "There is cake. There is always cake.", IsPublic = true },
        new("Night shift breakfast", TeamPlans.Wellness, "wellness-lead", -100, 0)
        {
            Starts = new(7, 0), Minutes = 60, Repeats = "FREQ=DAILY;COUNT=7", About = "For everybody who was awake while the others danced.", Place = "Welfare tent",
        },

        new("Work weekend at the warehouse", TeamPlans.Infrastructure, "infrastructure-lead", -112, -92)
        {
            On = IsoDayOfWeek.Saturday, Days = 2, About = "We sort the poles, count the pegs and throw away what we promised to throw away last year.\n\nLunch is on us. Sleeping bags are on you.", Place = "Warehouse, Lleida", IsPublic = true,
        },
        new("Work weekend at the warehouse", TeamPlans.Infrastructure, "infrastructure-lead", -112, -64)
        {
            On = IsoDayOfWeek.Saturday, Days = 2, About = "Second round: painting, and the big shade goes up once to see if it still can.", Place = "Warehouse, Lleida", IsPublic = true,
        },
        new("First aid refresher", TeamPlans.Welfare, "welfare-lead", -90, -66) { On = IsoDayOfWeek.Saturday, Starts = new(10, 0), Minutes = 240, About = "With a real nurse and a doll called **Paco**.", Place = "Centre Cívic, Barcelona" },
        new("Radio training", TeamPlans.Gate, "gate-lead", -88, -66) { On = IsoDayOfWeek.Saturday, Starts = new(11, 0), Minutes = 60, About = "Press, wait, talk. In that order.", Place = "Online", Link = "https://meet.example.org/radio" },
        new("Gate crew dinner", TeamPlans.Gate, "gate-lead", -86, -66) { On = IsoDayOfWeek.Saturday, Starts = new(20, 30), Minutes = 300, About = "It ends when it ends.", Place = "Checkpoint's place, Gràcia" },
        new("Tool Sunday", TeamPlans.Werkhaus, "production-second", -85, -65) { On = IsoDayOfWeek.Sunday, Starts = new(11, 0), Minutes = 180, About = "Bring a broken thing.", Place = "Werkhaus" },
        new(Mistake, TeamPlans.Werkhaus, "production-second", -85, -65) { On = IsoDayOfWeek.Sunday, Starts = new(11, 0), Minutes = 180 },
        new(Later, TeamPlans.CityPlanning, NamedPeople.MapMaker, -89, -68) { Starts = new(18, 0), Minutes = 90, About = "Twenty barrios, one field. Come and see who your neighbours are.", Place = "Online", Link = "https://meet.example.org/map" },
        new("Meeting with the town hall of Castejón about water, dust, the road, the other road, and who pays for the sign", TeamPlans.SiteOperations, "site-lead", -84, -62)
        {
            Starts = new(12, 0), Minutes = 60, Place = "Ajuntament / Ayuntamiento, Plaza Mayor 1, first door on the left behind the bakery",
        },
        new("How to run a shift", TeamPlans.Production, "production-second", -82, -70) { Starts = new(18, 30), Minutes = 45, About = "Forty-five minutes for everybody who leads one for the first time.", Place = "Online", Link = "https://meet.example.org/shifts" },
        new("Power walk", TeamPlans.Power, "power-lead", -80, -58) { Starts = new(9, 0), Minutes = 480, About = "We walk the site and decide where the generators go. Good shoes.", Place = "The site" },
        new("Build", TeamPlans.Production, "production-lead", -260, -25) { Days = 25, About = "The site opens for the build crew. See your shifts for the days you are on.", IsPublic = true },
        new("Strike", TeamPlans.Production, "production-lead", -260, 7) { Days = 8, About = "Everything goes back into its box. **Nothing** stays behind.", IsPublic = true },

        new("Looking back at last year", TeamPlans.Production, NamedPeople.Chair, -350, -340) { On = IsoDayOfWeek.Saturday, Starts = new(16, 0), Minutes = 180, About = "What worked, what fell over, and who caught it.", Place = "Ateneu, Barcelona" },
        new("Thank-you picnic", TeamPlans.Wellness, "ohana-lead", -338, -320) { On = IsoDayOfWeek.Sunday, Starts = new(13, 0), Minutes = 300, Place = "Parc de la Ciutadella" },
    ];
}
