using System.Net;
using Humans.DemoData.People;

namespace Humans.DemoData.Expenses;

/// <summary>How far a claim gets.</summary>
internal enum Fate
{
    Draft,
    Withdrawn,
    Waiting,
    SentBackByCoordinator,
    Endorsed,
    SentBackByTreasurer,
    Approved,
}

/// <summary>
/// Somebody who paid something for the association asks for it back. <paramref name="Who"/> is a role,
/// <paramref name="Day"/> when they send it in, and <paramref name="For"/> the account it belongs to: a budget category
/// or one of Finance's own.
/// </summary>
internal sealed record ExpensePlan(string Who, int Day, string For, string Subject, Fate Fate, params SpentPlan[] Spent)
{
    /// <summary>Days from sending it in to the coordinator's answer, and from there to the treasurer's.</summary>
    public int Pace { get; init; } = 2;

    public decimal? EndorsedUpTo { get; init; }
    public decimal? ApprovedUpTo { get; init; }

    /// <summary>What the coordinator or the treasurer wrote when they sent it back or turned one thing down.</summary>
    public string? Reason { get; init; }

    /// <summary>The treasurer files it for somebody who can't.</summary>
    public bool IsOnBehalf { get; init; }

    /// <summary>The promise it uses up, by pot and name.</summary>
    public (string Pot, string For)? Promise { get; init; }

    /// <summary>What Holded answers when the app sends it over.</summary>
    public (HttpStatusCode Status, string Message)? Trouble { get; init; }

    /// <summary>Approved so late that the app hasn't sent it to Holded yet.</summary>
    public bool IsLeftWaiting { get; init; }
}

/// <summary>One line of a claim. <paramref name="Shop"/> is on the receipt; without one there is no receipt.</summary>
internal sealed record SpentPlan(string What, decimal Amount, string? Shop)
{
    /// <summary>An invoice comes with what was really paid.</summary>
    public (string What, decimal Amount)[]? Paid { get; init; }

    /// <summary>Why there is no receipt. Only the treasurer can add such a line.</summary>
    public string? WithoutReceipt { get; init; }

    /// <summary>The coordinator doesn't pay this one back.</summary>
    public bool IsDeclined { get; init; }
}

internal static class ExpensePlans
{
    private const string Gate = "Gate";
    private const string Infrastructure = "Infrastructure";
    private const string Power = "Power";
    private const string Production = "Production & Logistics";
    private const string Site = "Site Operations";
    private const string Wellness = "Participant Wellness";

    private const string TravelMoney = "Low income travel support";

    private const string Hardware = "Ferretería Casa Julián";
    private const string Fuel = "Gasolinera La Cruz";

    /// <summary>Examples that banks and payment companies print in their manuals. None is anybody's.</summary>
    public static readonly IReadOnlyDictionary<string, string> Ibans = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["infrastructure-lead"] = "ES9121000418450200051332",
        ["production-lead"] = "ES6621000418401234567891",
        ["gate-second"] = "ES6000491500051234567892",
        [NamedPeople.Volunteer] = "ES9420805801101234567891",
        ["site-lead"] = "ES9000246912501234567891",
        ["power-lead"] = "IT60X0542811101000000123456",
        ["production-second"] = "FR1420041010050500013M02606",
        ["consent-lead"] = "FR7630006000011234567890189",
        [NamedPeople.Keen] = "NL91ABNA0417164300",
        ["ice-lead"] = "NL39RABO0300065264",
        [NamedPeople.LongName] = "AT611904300234573201",
        ["ohana-lead"] = "PT50000201231234567890154",
        ["wellness-lead"] = "GB29NWBK60161331926819",
        ["welfare-lead"] = "DE89370400440532013000",
        ["infrastructure-second"] = "DK5000400440116243",
        ["gate-lead"] = "PL61109010140000071219812874",
        ["ice-baby"] = "SE4550000000058398257466",
        [NamedPeople.Founder] = "ES7100302053091234567895",
    };

    public static readonly IReadOnlyList<ExpensePlan> All =
    [
        new(NamedPeople.Founder, -728, "Food", "Bread and fruit for the first event", Fate.Approved,
            new("Bread, forty loaves", 58.00m, "Panadería Sol"), new("Oranges and apples", 41.30m, "Mercado de Abastos")),
        new("infrastructure-lead", -724, Power, "Lamps for the first event", Fate.Approved, new SpentPlan("Festoon lamps, thirty metres", 87.50m, "Cables y Luces")),

        // Last year. All paid back long ago, but for the two nobody ever touched again.
        new("infrastructure-lead", -430, Infrastructure, "Tools for the first site visit", Fate.Approved,
            new("Post hole digger", 64.90m, Hardware), new("String and stakes", 18.35m, Hardware)),
        new("production-lead", -424, Production, "First site visit, fuel and tolls", Fate.Approved,
            new("Fuel", 71.20m, Fuel), new("Toll, both ways", 22.90m, "Peaje Ebro Norte"),
            new("Lunch for three", 38.50m, "Bar La Parada") { IsDeclined = true }) { Reason = "We don't pay for lunch on a visit of one day." },
        new("gate-lead", -418, Gate, "Lamps for the gate", Fate.Approved, new SpentPlan("Solar lamps, six", 89.94m, "Cables y Luces")),
        new("power-lead", -412, Power, "Sockets and fuses", Fate.Approved, new("Fuses", 23.10m, "Cables y Luces"), new("Sockets, twelve", 57.60m, "Cables y Luces")),
        new("site-lead", -409, Site, "Paint and brushes for the signs", Fate.Approved, new SpentPlan("Paint, four colours, and brushes", 46.75m, "Pinturas Moncayo")),
        new("welfare-lead", -405, Wellness, "The quiet tent: tea, blankets and lamps", Fate.Approved,
            new("Blankets, ten", 119.00m, "Textil Hogar Ebro"), new("Tea and honey", 34.80m, "Supermercado El Molino"), new("Lamps", 42.00m, "Cables y Luces")),
        new(NamedPeople.Keen, -399, Infrastructure, "Rope, a lot of it", Fate.Approved, new SpentPlan("Rope, 200 metres", 88.20m, "Cordelería Delta")),
        new("infrastructure-second", -386, Infrastructure, "Shade cloth", Fate.Approved,
            new SpentPlan("Shade cloth, 120 square metres", 640.00m, "Toldos Bardena") { Paid = [("Bank transfer", 640.00m)] }),
        new("ohana-lead", -382, Wellness, "Bedding for the rooms", Fate.Approved, new SpentPlan("Sheets and pillows for eight", 212.45m, "Textil Hogar Ebro")),
        new("production-second", -376, Production, "A second van for the weekend", Fate.Approved,
            new SpentPlan("Van, three days", 286.00m, "Furgonetas Cierzo") { Paid = [("Deposit", 100.00m), ("The rest, on return", 186.00m)] }),
        new(NamedPeople.Keen, -372, Infrastructure, "Work boots", Fate.Withdrawn, new SpentPlan("Boots, size 45", 79.90m, "Calzados Pilar")),
        new("gate-second", -368, Gate, "Water and ice for the queue", Fate.Approved, new SpentPlan("Water, twenty boxes", 37.60m, "Supermercado El Molino")),
        new("wellness-lead", -364, Wellness, "First-aid refills", Fate.Approved, new SpentPlan("Bandages, plasters and saline", 96.30m, "Farmacia Plaza Mayor")),
        new("power-lead", -360, Power, "Diesel, when the card was refused", Fate.Approved, new SpentPlan("Diesel, 90 litres", 142.00m, Fuel)),
        new("site-lead", -352, Site, "Rubbish bags, and the tip", Fate.Approved,
            new("Rubbish bags", 45.20m, Hardware), new("Fee at the tip", 20.00m, Shop: null) { WithoutReceipt = "The tip takes cash and gives no receipts." }),
        new("ohana-lead", -350, Wellness, "Taxi home", Fate.SentBackByTreasurer, new SpentPlan("Taxi, Barcelona", 64.00m, "Taxi")) { Reason = "Travel home is on each of us. There was a seat on the bus." },
        new("production-lead", -349, Production, "Cleaning three vans", Fate.Approved, new SpentPlan("Cleaning, inside and out", 75.00m, "Lavadero Sol")),
        new("consent-lead", -352, TravelMoney, "The journey from Marseille", Fate.Approved,
            new("Bus from Marseille", 58.90m, "Autocars du Midi"), new("Train from Barcelona", 37.90m, "Tren")) { Promise = ("Travel support, last year", "Marseille") },
        new("gate-second", -350, TravelMoney, "The journey from Sevilla", Fate.Approved, new SpentPlan("Night bus, both ways", 142.00m, "Autobuses Giralda")) { Promise = ("Travel support, last year", "Sevilla") },

        // This year.
        new(NamedPeople.Volunteer, -262, Site, "Boxes for the lost property", Fate.Approved, new SpentPlan("Boxes with lids, six", 27.90m, "Papelería Mina")),
        new(NamedPeople.LongName, -250, Gate, "Fairy lights for the gate", Fate.Approved, new SpentPlan("Fairy lights, forty metres", 118.80m, "Cables y Luces")) { EndorsedUpTo = 100m },
        new("infrastructure-second", -236, Infrastructure, "Tarpaulins, end of season", Fate.Approved, new SpentPlan("Tarpaulins, four", 164.00m, "Toldos Bardena")),
        new("production-lead", -198, Production, "Fuel, meeting with the landowner", Fate.Approved, new SpentPlan("Fuel", 52.35m, Fuel)),
        new(NamedPeople.Volunteer, -180, "Workgroups / Welcome guide", "Printing the draft of the welcome guide", Fate.Approved,
            new SpentPlan("Twelve copies, stapled", 33.60m, "Imprenta Tipo Móvil")),
        new("power-lead", -174, "Workshop materials", "Steel and gas for the welding course", Fate.Approved,
            new("Steel, offcuts", 64.00m, "Hierros Tormo"), new("Gas", 71.50m, "Gases Moncayo")) { Promise = ("Workshop materials", "Welding course") },
        new(NamedPeople.Keen, -160, Infrastructure, "Gloves for the workday", Fate.Approved, new SpentPlan("Gloves, twenty pairs", 41.75m, Hardware)),
        new(NamedPeople.Volunteer, -152, "Workshop materials", "Inner tubes and patches for the bike evening", Fate.Approved, new SpentPlan("Tubes, patches and oil", 48.20m, "Taller Bici Errante"))
            { Promise = ("Workshop materials", "Bike repair evening") },
        new("gate-lead", -140, Gate, "Stamps and ink", Fate.Approved, new SpentPlan("Two stamps and an ink pad", 22.40m, "Papelería Mina")),
        new("power-lead", -126, Power, "Cable tester", Fate.Approved, new SpentPlan("Cable tester", 79.00m, "Cables y Luces")),
        new("infrastructure-lead", -112, Infrastructure, "Site visit by train and bus", Fate.Approved,
            new("Train to Zaragoza and back", 46.20m, "Tren"), new("Bus to the site", 12.80m, "Autobuses Bajo Ebro"),
            new("Dinner with friends", 24.00m, "Bar La Parada") { IsDeclined = true }) { Reason = "Only the journey, please." },
        new("production-second", -106, Production, "A van for the test camp", Fate.Approved,
            new SpentPlan("Van, two days", 240.00m, "Furgonetas Cierzo") { Paid = [("Card payment", 240.00m)] }),
        new("wellness-lead", -101, Wellness, "Kettle and cups", Fate.Approved, new SpentPlan("Kettle, and thirty enamel cups", 58.90m, "Menaje Aragón")),
        new("ice-lead", -97, Site, "Thermometers for the ice truck", Fate.Approved, new SpentPlan("Thermometers, three", 36.00m, Hardware)),
        new("site-lead", -93, Site, "Locks and labels", Fate.Approved, new("Padlocks, eight", 31.20m, Hardware), new("Waterproof labels", 15.95m, "Papelería Mina")),
        new("ohana-lead", -91, Wellness, "Curtains for the rooms", Fate.Approved, new SpentPlan("Curtains, five windows", 133.00m, "Textil Hogar Ebro")),
        new("consent-lead", -90, TravelMoney, "The journey to the first meeting", Fate.Approved, new SpentPlan("Train from Marseille, both ways", 118.00m, "Trains du Sud"))
            { Promise = ("Travel support", "Marseille") },
        new("infrastructure-second", -85, Infrastructure, "Laser level, second hand", Fate.Approved, new SpentPlan("Laser level", 149.00m, "Segunda Vuelta")) { IsOnBehalf = true },
        new("infrastructure-lead", -83, Infrastructure, "Shade poles", Fate.Approved, new("Steel poles, sixteen", 236.00m, "Hierros Tormo"), new("Bolts and plates", 84.00m, Hardware)) { ApprovedUpTo = 250m },

        new("infrastructure-second", -82, "Art grants", "Paper and wire for the lantern parade", Fate.Approved,
            new("Rice paper, two rolls", 188.00m, "Papelería Mina"), new("Wire and glue", 74.35m, Hardware), new("Lamps, sixty", 149.95m, "Cables y Luces")) { Promise = ("Creativity grants", "Lantern parade") },

        new(NamedPeople.Volunteer, -80, Site, "Notebooks for the shift leads", Fate.Approved, new SpentPlan("Notebooks, ten", 12.50m, "Papelería Mina"))
            { Trouble = (HttpStatusCode.UnprocessableEntity, "The contact's tax number is not valid.") },
        new(NamedPeople.Keen, -79, Infrastructure, "Ratchet straps", Fate.Endorsed, new SpentPlan("Ratchet straps, twelve", 66.00m, Hardware)),
        new("gate-second", -78, Gate, "Vests for the gate crew", Fate.Waiting, new SpentPlan("Yellow vests, twenty", 94.00m, "Ropa Laboral Ebro")),
        new("power-lead", -78, "Art grants", "Frame for the mirror maze", Fate.Waiting, new SpentPlan("Steel tube, forty metres", 318.40m, "Hierros Tormo")) { Promise = ("Creativity grants", "Mirror maze") },
        new("gate-second", -76, TravelMoney, "The journey to the site visit", Fate.Waiting, new SpentPlan("Train from Sevilla, both ways", 164.60m, "Tren")) { Promise = ("Travel support", "Sevilla") },
        new(NamedPeople.LongName, -77, Wellness, "Fairy lights for the quiet tent, warm white, on a timer so nobody has to get up to switch them off", Fate.Waiting,
            new SpentPlan("Fairy lights, warm white, thirty metres, with timer", 84.90m, "Cables y Luces")),
        new("welfare-lead", -77, Wellness, "First-aid course for eight", Fate.Endorsed,
            new SpentPlan("Course, eight people", 480.00m, "Aula de Auxilio") { Paid = [("First half", 240.00m)] }) { EndorsedUpTo = 240m },
        new("production-second", -76, Production, "Fuel, second visit", Fate.SentBackByCoordinator, new SpentPlan("Diesel", 61.30m, Fuel)) { Reason = "This receipt says diesel, and that van runs on petrol. Which one is it?" },
        new("ice-baby", -76, Site, "A sign for the ice bar", Fate.SentBackByTreasurer, new SpentPlan("Painted sign", 55.00m, "Rótulos La Pajarita")) { Reason = "The ice bar pays for this out of its own sales." },
        new(NamedPeople.Volunteer, -75, Site, "Paint for the lost property hut", Fate.Draft, new SpentPlan("Blue paint", 28.40m, Shop: null)),
        new("power-lead", -75, Power, "Extension leads", Fate.Approved, new SpentPlan("Extension leads, eight", 104.60m, "Cables y Luces")) { Trouble = (HttpStatusCode.ServiceUnavailable, "Service unavailable") },
        new("site-lead", -75, Site, "Tape", Fate.Approved, new SpentPlan("Marking tape, five rolls", 18.20m, Hardware)) { IsLeftWaiting = true },
        new("gate-lead", -73, Gate, "Radio batteries", Fate.Withdrawn, new SpentPlan("Batteries", 29.90m, "Cables y Luces")),
        new(NamedPeople.Twice, -72, Gate, "Posters for Bruxelles", Fate.Draft, new SpentPlan("Posters, A3", 16.00m, "Imprenta Tipo Móvil")),
    ];
}
