using Humans.DemoData.People;
using Humans.Rideshare.Domain;

namespace Humans.DemoData.Rides;

/// <summary>
/// A lift somebody offers. <paramref name="Leaves"/> is the day they drive, <paramref name="Posted"/> the day they say
/// so; both count from the gate opening. The app adds the way back by itself.
/// </summary>
internal sealed record Lift(string Key, string Driver, string From, int Leaves, int Posted, int Seats, LuggageSize Room)
{
    public string[] Via { get; init; } = [];
    public VehicleType Vehicle { get; init; } = VehicleType.Car;

    /// <summary>Days on the road.</summary>
    public int Days { get; init; } = 1;
    public string? Overnight { get; init; }
    public string? RoomNote { get; init; }
    public string? HouseRules { get; init; }
    public bool Detours { get; init; }
    public CostSharing Cost { get; init; } = CostSharing.ShareFuel;
    public string? CostNote { get; init; }
}

/// <summary>Somebody who needs a lift. <paramref name="Day"/> is the day they want to travel.</summary>
internal sealed record Lifter(string Key, string Who, string From, int Day, int Posted, int People, LuggageSize Luggage)
{
    public bool IsWayHome { get; init; }
    public bool PaysFuel { get; init; } = true;
    public string? Notes { get; init; }
}

/// <summary>
/// A rider asks for a seat in <paramref name="Lift"/>; or its driver answers <see cref="Request"/>. The other side
/// says yes or no two days later, or nothing yet.
/// </summary>
internal sealed record Ask(string Lift, string Who, int Day, int Seats, InterestStatus Ends, string? Message)
{
    public bool IsWayHome { get; init; }

    /// <summary>The request the driver answers. Null when a rider asks.</summary>
    public string? Request { get; init; }
}

internal static class RidePlans
{
    public const string Airport = "Barcelona airport";

    /// <summary>The build crew's van. One seat is still free.</summary>
    public const string Build = "ride:build";

    /// <summary>The driver flies home, so there is no way back.</summary>
    public const string OneWay = "ride:toulouse";

    /// <summary>Stays two days longer than everybody else.</summary>
    public const string LeavesLate = "ride:valencia";

    /// <summary>The car didn't pass its inspection.</summary>
    public const string Broken = "ride:paris";

    public static readonly IReadOnlyList<Lift> Lifts =
    [
        new(Build, "infrastructure-second", "Barcelona", -14, -101, 6, LuggageSize.Minimal)
        {
            Via = ["Lleida"], Vehicle = VehicleType.Van, Cost = CostSharing.Free,
            RoomNote = "The back is full of shade cloth. One rucksack each.", HouseRules = "Build crew first. We leave at six, and six means six.",
        },
        new("ride:barcelona", From("Barcelona", 0), "Barcelona", -1, -94, 6, LuggageSize.Lots)
        {
            Via = ["Lleida"], Vehicle = VehicleType.Van, Detours = true,
            RoomNote = "Two bikes fit on the roof. A sofa doesn't. We measured.", CostNote = "About €15 each",
        },
        new("ride:madrid", NamedPeople.Keen, "Madrid", -1, -92, 3, LuggageSize.Moderate) { Via = ["Zaragoza"], HouseRules = "No smoking. Singing is compulsory.", CostNote = "Around €20, or a good story" },
        new("ride:sevilla", From("Sevilla", 0), "Sevilla", -2, -90, 3, LuggageSize.Moderate)
        {
            Via = ["Córdoba", "Madrid"], Days = 2, Overnight = "Una noche en Madrid, en casa de mi prima. Trae esterilla.", Detours = true,
        },
        new("ride:berlin", From("Berlin", 0), "Berlin", -3, -89, 4, LuggageSize.Huge)
        {
            Via = ["Freiburg", "Lyon", "Perpignan"], Vehicle = VehicleType.Van, Days = 3,
            Overnight = "Zwei Nächte: ein Campingplatz bei Freiburg und dann bei Freunden in Lyon.",
            RoomNote = "High roof, so tall things are fine. Tell us how tall.", HouseRules = "No smoking and no dogs, because one of us sneezes. We listen to audiobooks.",
            CostNote = "About €90 each, there and back",
        },
        new("ride:amsterdam", From("Amsterdam", 0), "Amsterdam", -3, -88, 5, LuggageSize.Lots)
        {
            Via = ["Paris", "Bordeaux"], Vehicle = VehicleType.Other, Days = 4, Overnight = "Wherever it stops. It decides, not us.",
            RoomNote = "It is a 1978 fire engine and it does 80 downhill.", HouseRules = "You take a turn on the bell.", Cost = CostSharing.Other,
            CostNote = "She drinks. We split fuel, tolls and whatever falls off",
        },
        new("ride:lyon", From("Lyon", 0), "Lyon", -1, -86, 3, LuggageSize.Moderate) { Via = ["Montpellier", "Barcelona"], Detours = true, HouseRules = "Départ à 5 h. Je ne parle pas avant 9 h." },
        new(LeavesLate, From("Valencia", 0), "Valencia", 0, -85, 4, LuggageSize.Moderate) { Via = ["Teruel"], Cost = CostSharing.Free },
        new("ride:porto", From("Porto", 0), "Porto", -2, -83, 4, LuggageSize.Lots) { Via = ["Salamanca", "Burgos"], Vehicle = VehicleType.Van, Days = 2, Overnight = "Burgos. There is a cheap hostel, or the van." },
        new(OneWay, From("Toulouse", 0), "Toulouse", 0, -82, 4, LuggageSize.Minimal) { Cost = CostSharing.ShareFuel, HouseRules = "Aller simple : je rentre en avion." },
        new("ride:airport", From("Tarragona", 0), Airport, -1, -80, 4, LuggageSize.Moderate) { Via = ["Tarragona"], RoomNote = "Faig dos viatges: a les 11 h i a les 17 h.", Detours = true },
        new(Broken, From("Paris", 0), "Paris", -2, -84, 3, LuggageSize.Moderate) { Via = ["Toulouse"], Days = 2 },
        new("ride:milano", From("Milano", 0), "Milano", -2, -78, 2, LuggageSize.Minimal) { Via = ["Genova", "Montpellier"], Days = 2, RoomNote = "È una Panda. Siate piccoli." },
        new("ride:madrid-late", From("Madrid", 1), "Madrid", 1, -76, 2, LuggageSize.Moderate) { Via = ["Zaragoza"] },
    ];

    public static readonly IReadOnlyList<Lifter> Requests =
    [
        new("lift:ukulele", From("London", 0), Airport, -1, -87, 2, LuggageSize.Moderate) { Notes = "We land at 14:20 with two rucksacks and a ukulele." },
        new("lift:malaga", From("Málaga", 0), "Málaga", -1, -86, 1, LuggageSize.Moderate) { Notes = "Puedo ir hasta Córdoba en tren si os viene mejor." },
        new("lift:giraffe", From("Paris", 1), "Paris", -1, -81, 1, LuggageSize.Huge) { Notes = "Une girafe en papier mâché de trois mètres. **Elle se plie.**" },
        new("lift:roma", From("Roma", 0), "Barcelona", -1, -79, 3, LuggageSize.Lots) { Notes = "Arriviamo con la nave da Civitavecchia alle 18:45. Cuciniamo per chi ci porta." },
        new("lift:student", NamedPeople.Volunteer, "Zaragoza", 0, -77, 1, LuggageSize.Minimal) { PaysFuel = false, Notes = "I have very little money and very good sandwiches." },
        new("lift:bilbao", From("Leeds", 0), "Bilbao", 1, -75, 2, LuggageSize.Moderate) { Notes = "Off the ferry from Portsmouth at 08:00." },
        new("lift:gone", From("Glasgow", 0), Airport, 0, -82, 1, LuggageSize.Moderate),
        new("lift:home-airport", From("Brighton", 0), Airport, 5, -76, 1, LuggageSize.Moderate) { IsWayHome = true, Notes = "My flight is at 21:30, so any time before lunch." },
        new("lift:home-lisboa", From("Lisboa", 0), "Lisboa", 6, -74, 2, LuggageSize.Lots) { IsWayHome = true },
    ];

    /// <summary>Found another way.</summary>
    public const string Gone = "lift:gone";

    public static readonly IReadOnlyList<Ask> Asks =
    [
        .. Enumerable.Range(1, 3).Select(i => new Ask(Build, From("Barcelona", i), -99 + i, 1, InterestStatus.Accepted, null)),
        new(Build, From("Manresa", 0), -95, 2, InterestStatus.Accepted, "Som dos i portem guants."),
        new("ride:barcelona", From("Manresa", 1), -90, 1, InterestStatus.Accepted, "Puc pujar a Lleida?"),
        new("ride:barcelona", From("Palma", 0), -88, 2, InterestStatus.Accepted, "Arribem amb el ferri de les set. Portem ensaïmades."),
        new("ride:barcelona", From("Tarragona", 1), -74, 1, InterestStatus.Pending, "Porto una bici. Encara hi cap?"),
        new("ride:madrid", From("Madrid", 2), -90, 1, InterestStatus.Accepted, null),
        new("ride:madrid", From("Madrid", 3), -89, 2, InterestStatus.Accepted, "Somos dos y sabemos todas las de Raffaella Carrà."),
        new("ride:sevilla", From("Sevilla", 1), -84, 1, InterestStatus.Accepted, null),
        new("ride:sevilla", From("Málaga", 0), -80, 1, InterestStatus.Pending, null) { Request = "lift:malaga" },
        new("ride:berlin", From("Leipzig", 0), -86, 1, InterestStatus.Accepted, "Ich kann fahren und habe einen Führerschein für Anhänger."),
        new("ride:berlin", From("Freiburg", 0), -85, 1, InterestStatus.Accepted, "I'd get on in Freiburg. I bring pretzels."),
        new("ride:berlin", From("Berlin", 1), -80, 2, InterestStatus.Declined, "Wir sind zu zweit und haben zwei sehr ruhige Hunde."),
        new("ride:berlin", From("München", 0), -73, 1, InterestStatus.Pending, null),
        new("ride:amsterdam", From("Den Haag", 0), -85, 1, InterestStatus.Accepted, "I will ring the bell with honour."),
        new("ride:amsterdam", From("Gent", 0), -83, 2, InterestStatus.Withdrawn, "Kunnen jullie langs Gent rijden?"),
        new("ride:amsterdam", From("Paris", 1), -79, 0, InterestStatus.Accepted, "She is folded? Then she can lie on the ladder.") { Request = "lift:giraffe" },
        new("ride:lyon", From("Lyon", 1), -80, 1, InterestStatus.Accepted, "Parfait, moi non plus."),
        new("ride:airport", From("London", 0), -78, 0, InterestStatus.Pending, "I am there at five anyway. The ukulele sits in front.") { Request = "lift:ukulele" },
        new("ride:airport", From("Coimbra", 0), -73, 1, InterestStatus.Pending, "The 17:00 one, please."),
        new(LeavesLate, NamedPeople.Volunteer, -75, 1, InterestStatus.Accepted, "Could you pick me up in Teruel?"),
        new(Broken, From("Rennes", 0), -80, 1, InterestStatus.Accepted, null),
        new("ride:madrid", NamedPeople.Volunteer, -74, 1, InterestStatus.Pending, "Any chance of a lift home?") { IsWayHome = true },
        new("ride:airport", From("Brighton", 0), -73, 0, InterestStatus.Accepted, "We leave at ten. You'll have time for breakfast.") { IsWayHome = true, Request = "lift:home-airport" },
    ];

    /// <summary>Somebody who really lives in <paramref name="city"/>.</summary>
    private static string From(string city, int number) => Crowd.All
        .Where(p => p.Standing is Standing.Active && p.Joined < -104 && string.Equals(p.City, city, StringComparison.Ordinal))
        .ElementAt(number).Role;
}
