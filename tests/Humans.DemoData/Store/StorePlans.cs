using Humans.DemoData.Barrios;
using Humans.DemoData.Finance;
using Humans.DemoData.Teams;

namespace Humans.DemoData.Store;

/// <summary>
/// Something the store sells, at a <paramref name="Price"/> before tax, until <paramref name="Until"/> days from the
/// gate opening. The deposit comes back after the event.
/// </summary>
internal sealed record ProductPlan(string Key, string Name, string About, decimal Price, int Vat, decimal? Deposit, int Until)
{
    /// <summary>Price and deposit a year ago. Null: it is new.</summary>
    public (decimal Price, decimal? Deposit)? LastYear { get; init; }

    /// <summary>Where the money from barrios is booked, what it costs, and what teams used of it.</summary>
    public (int Income, int? Cost, int? Used)? Books { get; init; }
}

/// <summary>Whom the invoice is for. The tax numbers are too short to be real ones.</summary>
internal sealed record BuyerPlan(string Name, string TaxId, string Address, string Country);

internal enum Paying
{
    Card,

    /// <summary>From a bank account through Stripe: the money comes five days later.</summary>
    Debit,

    /// <summary>The same, but the bank sends it back.</summary>
    DebitReturned,

    /// <summary>Opened Stripe's page and walked away.</summary>
    GaveUp,

    /// <summary>Has Stripe's page open right now.</summary>
    Deciding,

    /// <summary>Paid, but Stripe's message never reached the app.</summary>
    NobodyHeard,

    /// <summary>Straight to the association's bank.</summary>
    Bank,
}

/// <summary>On <paramref name="Day"/>, all that is owed unless there is an <paramref name="Amount"/>.</summary>
internal sealed record PaymentPlan(int Day, Paying How, decimal? Amount = null);

/// <summary>How far an order of last year got once the event was over.</summary>
internal enum Ending
{
    /// <summary>The deposit was handed back, and that is it.</summary>
    DepositsBack,

    /// <summary>Somebody still has to send the invoice.</summary>
    Settled,

    Invoiced,

    /// <summary>Invoiced, but Holded doesn't answer halfway through booking the money.</summary>
    Interrupted,
}

/// <summary>What a barrio or a team orders, by <see cref="ProductPlan.Key"/>.</summary>
internal sealed record OrderPlan(string Who, int Day, params (string Product, int Count)[] Lines)
{
    public BuyerPlan? Buyer { get; init; }
    public PaymentPlan[] Paid { get; init; } = [];

    /// <summary>They change their mind about one of the lines.</summary>
    public (int Day, string Product, int Count)? Changed { get; init; }

    /// <summary>What didn't come back after the event, so that deposit stays.</summary>
    public (string Product, int Count)[] Lost { get; init; } = [];

    /// <summary>Why the association lets the rest go.</summary>
    public string? LetGo { get; init; }

    public Ending Ending { get; init; }
    public bool IsTeam => Who.StartsWith("team:", StringComparison.Ordinal);
}

internal static class StorePlans
{
    public const string Container = "container";
    public const string HalfContainer = "half-container";
    public const string Water = "water";
    public const string Power = "power";
    public const string MuchPower = "much-power";
    private const string Toilet = "toilet";
    private const string Extinguisher = "extinguisher";
    private const string Ice = "ice";
    private const string Shade = "shade";
    private const string Bike = "bike";
    private const string Clean = "clean";

    public const string Leaving = "barrio:etxe-txikia";

    /// <summary>Some still miss an account, one can't be ordered any more, and one is taken off the list.</summary>
    public static readonly IReadOnlyList<ProductPlan> Products =
    [
        new(Container, "Container, 20 ft", """
            Yours from the first day of build to the last day of strike. We put it on your spot; you bring the padlock.

            **The deposit comes back when it is empty and swept.**
            """, 275m, 21, 150m, -60)
        {
            LastYear = (265m, 150m), Books = (BookkeepingPlans.ContainerSales, BookkeepingPlans.ContainerCosts, BookkeepingPlans.ContainersUsed),
        },
        new(HalfContainer, "Half a container, shared", "You share it with a barrio we choose. There is a line on the floor.", 145m, 21, 75m, -60)
        {
            Books = (BookkeepingPlans.ContainerSales, BookkeepingPlans.ContainerCosts, BookkeepingPlans.ContainersUsed),
        },
        new(Water, "Water cube, 1,000 litres", "Drinking water in a cube with a tap. A person uses about ten litres a day.", 26m, 10, 90m, -21)
        {
            LastYear = (24m, 75m), Books = (BookkeepingPlans.WaterSales, BookkeepingPlans.WaterCosts, BookkeepingPlans.WaterUsed),
        },
        new(Power, "Power, 16 amps", "Enough for lights, a fridge and a small sound system. Not for a kettle and an oven at the same time.", 90m, 21, null, -45)
        {
            LastYear = (85m, null), Books = (BookkeepingPlans.PowerSales, BookkeepingPlans.PowerCosts, BookkeepingPlans.PowerUsed),
        },
        new(MuchPower, "Power, 32 amps, three phases", "For stages and big kitchens. **Talk to Power before you order**: not every spot on the map can have it.", 230m, 21, 100m, -45)
        {
            LastYear = (205m, 100m), Books = (BookkeepingPlans.PowerSales, BookkeepingPlans.PowerCosts, BookkeepingPlans.PowerUsed),
        },
        new(Toilet, "A toilet of your own", "One cabin next to your barrio, emptied every second day.", 175m, 21, null, -64)
        {
            LastYear = (165m, null), Books = (BookkeepingPlans.ToiletSales, BookkeepingPlans.ToiletCosts, null),
        },
        new(Extinguisher, "Fire extinguisher", "Every kitchen needs one. So does everything with a flame.", 12m, 21, 25m, -21)
        {
            LastYear = (11m, 25m), Books = (BookkeepingPlans.BarrioSales, null, null),
        },
        new(Ice, "Ice for the week, 20 bags", "Pick up your bags at the ice stand, any day from nine to two.", 42m, 10, null, -14)
        {
            LastYear = (38m, null), Books = (BookkeepingPlans.IceSales, BookkeepingPlans.IceCosts, BookkeepingPlans.IceUsed),
        },
        new(Shade, "Shade cloth, 6 x 12 metres", "To keep. Comes with eyelets, without poles.", 64m, 21, null, -30)
        {
            Books = (BookkeepingPlans.BarrioSales, null, null),
        },
        new(Bike, "Cargo bike for the week", "Carries a fridge or two friends. Six of them, so first come, first served.", 35m, 21, 100m, -75),
        new(Clean, "Deposit for a clean spot", "Every barrio pays this one. It comes back when your spot looks as if you had never been there.", 0m, 21, 200m, -14)
        {
            LastYear = (0m, 150m), Books = (BookkeepingPlans.BarrioSales, null, null),
        },
    ];

    /// <summary>
    /// Two orders of last year are invoiced and booked without a hitch for every one that isn't: a barrio that still owes,
    /// one that is owed, one that never said who the invoice is for, a deposit that can't be split into cents.
    /// </summary>
    public static readonly IReadOnlyList<OrderPlan> LastYear =
    [
        new(BarrioPlans.Siesta, -462, (Container, 1), (Water, 4), (Power, 1), (Extinguisher, 2), (Clean, 1))
        {
            Buyer = new("Associació Can Migdia", "G-101", "Carrer de la Becaina 5, 17004 Girona", "ES"),
            Paid = [new(-460, Paying.Card, 300m), new(-420, Paying.Card)], Ending = Ending.Invoiced,
        },
        new(BarrioPlans.Loud, -460, (Container, 3), (MuchPower, 3), (Water, 8), (Toilet, 3), (Extinguisher, 4), (Clean, 1))
        {
            Buyer = new("Sonido Salvaje A.C.", "G-102", "Polígono El Trueno, nave 7, 50014 Zaragoza", "ES"),
            Paid = [new(-458, Paying.Card, 2000m), new(-415, Paying.Bank)], Lost = [(Extinguisher, 1)], Ending = Ending.Invoiced,
        },
        new(BarrioPlans.Tea, -458, (Water, 3), (Power, 1), (Clean, 1))
        {
            Buyer = new("The Soggy Biscuit CIC", "GB-103", "3 Kettle Lane, Bristol", "GB"),
            Paid = [new(-440, Paying.Card)], Lost = [(Water, 1)], Ending = Ending.Invoiced,
        },
        new(BarrioPlans.Workshop, -455, (Container, 2), (MuchPower, 1), (Water, 2), (Clean, 1))
        {
            Buyer = new("Taller Trencat S. Coop.", "F-104", "Calle del Tornillo 12, 46022 Valencia", "ES"),
            Paid = [new(-410, Paying.Bank)], Ending = Ending.Invoiced,
        },
        new("barrio:mala-idea", -450, (Container, 1), (MuchPower, 2), (Water, 5), (Ice, 2), (Toilet, 1), (Clean, 1))
        {
            Buyer = new("Mala Idea, asociación cultural", "G-105", "Plaza del Espejo 1, 28012 Madrid", "ES"),
            Paid = [new(-448, Paying.Card, 500m), new(-402, Paying.Card)], Changed = (-392, Ice, 0), Ending = Ending.Invoiced,
        },
        new(BarrioPlans.Family, -448, (Container, 1), (Water, 4), (Toilet, 2), (Extinguisher, 2), (Clean, 1))
        {
            Buyer = new("Stichting Gezellig", "NL-106", "Appelstraat 8, 3511 Utrecht", "NL"),
            Paid = [new(-430, Paying.Card)], Ending = Ending.Settled,
        },
        new("barrio:kleine-freiheit", -446, (Water, 3), (Power, 1), (Extinguisher, 1), (Clean, 1))
        {
            Buyer = new("Kleine Freiheit e.V.", "DE-107", "Saunaweg 3, 04107 Leipzig", "DE"),
            Paid = [new(-438, Paying.Debit)], Ending = Ending.Interrupted,
        },
        new(BarrioPlans.Cabaret, -444, (Container, 1), (MuchPower, 1), (Water, 3), (Toilet, 1), (Clean, 1))
        {
            Buyer = new("Les Moustaches, association loi 1901", "FR-108", "11 rue du Postiche, 59000 Lille", "FR"),
            Paid = [new(-405, Paying.Card)], Ending = Ending.Invoiced,
        },
        new("barrio:ultimo-baile", -442, (Container, 1), (MuchPower, 1), (Water, 2), (Clean, 1))
        {
            Buyer = new("Asociación El Último Baile", "G-109", "Calle Cumbia 8, 41002 Sevilla", "ES"),
            Paid = [new(-418, Paying.Card)], Lost = [(MuchPower, 1)], Ending = Ending.Settled,
        },
        new("barrio:arcadia-pixel", -440, (MuchPower, 1), (Extinguisher, 1), (Clean, 1))
        {
            Buyer = new("Arcadia Pixel S.C.P.", "J-110", "Calle Comecocos 80, 08032 Barcelona", "ES"),
            Paid = [new(-436, Paying.Card)], LetGo = "We raised the price after they had paid", Ending = Ending.Invoiced,
        },
        new("barrio:casa-queerida", -438, (Container, 1), (Water, 4), (Power, 2), (Toilet, 1), (Clean, 1))
        {
            Buyer = new("Casa Queerida, asociación", "G-111", "Travesía de la Purpurina 4, 28004 Madrid", "ES"),
            Paid = [new(-412, Paying.Bank)], Ending = Ending.Invoiced,
        },
        new("barrio:polpo", -433, (Water, 4), (Power, 1), (Ice, 3), (Clean, 1))
        {
            Buyer = new("Spaghetti Occidentali APS", "IT-112", "Via del Mestolo 9, 40121 Bologna", "IT"),
            Paid = [new(-431, Paying.Card, 300m)],
        },
        new("barrio:quiet-carriage", -428, (Power, 1)) { Paid = [new(-427, Paying.Card)], Ending = Ending.Invoiced },
        new(BarrioPlans.Stars, -426, (Power, 1), (Water, 1), (Clean, 1)) { Paid = [new(-424, Paying.Card)], Ending = Ending.Settled },
        new(BarrioPlans.LongName, -424, (Power, 1), (Extinguisher, 1), (Clean, 1)) { Paid = [new(-421, Paying.Card)] },
        // Never ordered anything, so the store's admin cleans up.
        new(Leaving, -422),

        new(TeamPlans.Production, -452, (Container, 2)),
        new(TeamPlans.Infrastructure, -445, (Container, 1), (MuchPower, 1), (Water, 2)),
        new(TeamPlans.Gate, -432, (Power, 1), (Water, 2), (Ice, 2)),
        new(TeamPlans.SiteOperations, -400, (Water, 2)),
    ];

    /// <summary>The buyer's details come along from last year's order.</summary>
    public static readonly IReadOnlyList<OrderPlan> ThisYear =
    [
        new(BarrioPlans.Siesta, -108, (Container, 1), (Water, 5), (Power, 1), (Extinguisher, 2), (Clean, 1))
        {
            Paid = [new(-106, Paying.Card, 500m), new(-79, Paying.Card)],
        },
        new(BarrioPlans.Workshop, -107, (Container, 2), (MuchPower, 1), (Water, 3), (Shade, 2), (Clean, 1))
        {
            // One shade cloth less after they paid, and nobody has sent the difference back yet.
            Paid = [new(-95, Paying.Bank)], Changed = (-88, Shade, 1),
        },
        new(BarrioPlans.Loud, -106, (Container, 4), (MuchPower, 3), (Water, 10), (Toilet, 3), (Extinguisher, 5), (Clean, 1))
        {
            Paid = [new(-104, Paying.Card, 2500m), new(-82, Paying.Bank, 1500m)],
        },
        new("barrio:mala-idea", -104, (Container, 1), (MuchPower, 2), (Water, 6), (Ice, 4), (Toilet, 2), (Clean, 1)) { Paid = [new(-97, Paying.DebitReturned)] },
        new(Leaving, -103, (Water, 1), (Power, 1), (Clean, 1))
        {
            Buyer = new("Etxe Txikia elkartea", "G-113", "Sukalde kalea 2, 48005 Bilbo", "ES"),
            Paid = [new(-100, Paying.Card)],
        },
        new("barrio:kleine-freiheit", -101, (HalfContainer, 1), (Water, 4), (Power, 1), (Extinguisher, 1), (Clean, 1)) { Paid = [new(-72, Paying.NobodyHeard)] },
        new(BarrioPlans.Cabaret, -100, (Container, 1), (MuchPower, 1), (Water, 4), (Toilet, 1), (Clean, 1)) { Paid = [new(-73, Paying.Debit)] },
        new("barrio:casa-queerida", -96, (Container, 1), (Water, 5), (Power, 2), (Toilet, 1), (Clean, 1)) { Paid = [new(-71, Paying.Deciding)] },
        new(BarrioPlans.Family, -94, (Container, 1), (Water, 6), (Toilet, 2), (Extinguisher, 2), (Clean, 1))
        {
            Paid = [new(-91, Paying.GaveUp), new(-88, Paying.Card)],
        },
        new("barrio:desert-otters", -90, (Water, 8), (Power, 1), (Shade, 1), (Clean, 1))
        {
            Buyer = new("Desert Otters vzw", "BE-114", "Otterdreef 21, 9000 Gent", "BE"),
            Paid = [new(-87, Paying.Card, 200m)], Changed = (-83, Water, 6),
        },
        new("barrio:arcadia-pixel", -86, (MuchPower, 1), (Extinguisher, 1), (Clean, 1)),
        new("barrio:polpo", -84, (Water, 4), (Power, 1), (Ice, 4), (Clean, 1)) { Paid = [new(-83, Paying.Card, 100m)] },
        new("barrio:post", -81, (Bike, 2), (Clean, 1))
        {
            Buyer = new("Correos y Suspiros", "G-115", "Calle del Sobre 1, 37001 Salamanca", "ES"),
            Paid = [new(-80, Paying.Card)],
        },
        new(BarrioPlans.Stars, -78),

        new(TeamPlans.Production, -109, (Container, 3)),
        new(TeamPlans.Gate, -105, (Power, 1), (Water, 2), (Toilet, 1)),
        new(TeamPlans.Infrastructure, -104, (Container, 2), (Water, 2)),
        new(TeamPlans.Ice, -102, (MuchPower, 1)),
        new(TeamPlans.Wellness, -76, (Water, 3)),
    ];

    /// <summary>One payment Holded never heard about, so that invoice waits.</summary>
    public static readonly string NotInHolded = BarrioPlans.Of(BarrioPlans.Cabaret).Email;

    /// <summary>Its bank took a day longer over the refund, and nobody looked again.</summary>
    public const string SlowRefund = BarrioPlans.Stars;

    /// <summary>The bank kept a little of this transfer, and nobody noticed.</summary>
    public const string ShortTransfer = "barrio:casa-queerida";

    public static ProductPlan ProductOf(string key) => Products.Single(p => string.Equals(p.Key, key, StringComparison.Ordinal));
}
