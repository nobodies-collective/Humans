using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using NodaTime;
using static Humans.DemoData.Host.PleoBooks;

namespace Humans.DemoData.Finance;

/// <summary>
/// Something paid with a Pleo card on <paramref name="Day"/>, by a person named by role. <paramref name="Euros"/> is
/// what it cost, so a refund is negative. <paramref name="Category"/> is one of the categories in Pleo.
/// </summary>
internal sealed record CardPlan(int Day, string Holder, string Shop, string ShopKind, decimal Euros, string? Category, string Note, int Receipts = 1)
{
    public bool IsOnline { get; init; }
    public Price? Foreign { get; init; }
    public string Country { get; init; } = "ESP";
}

/// <summary>What some organisers buy with the association's cards.</summary>
internal static class CardSpending
{
    private const string Power = "Dept - Power";
    private const string Infrastructure = "Dept - Infrastructure";
    private const string Production = "Dept - Production";
    private const string Canteen = "Dept - La Cantina";
    private const string Wellness = "Dept - Participant Wellness";
    private const string Creativity = "Dept - Creativity";
    private const string Unsure = "Dept - NoInfo";

    /// <summary>This year's budget accounts, which cards use from the latest purchases on.</summary>
    public const string PowerThisYear = "Departments / Power";
    public const string InfrastructureThisYear = "Departments / Infrastructure";

    /// <summary>Added in Pleo by somebody who didn't say where it is booked.</summary>
    private const string Unlinked = "Merch";

    /// <summary>A category the app knows by another name, so somebody has to say which one it is.</summary>
    public static readonly string CleaningUp = VendorIds.Of("pleo-category", 2);

    private const string Tools = "5251";
    private const string Food = "5411";
    private const string Fuel = "5541";
    private const string Roads = "4784";
    private const string Cloth = "5949";
    private const string Paper = "5943";
    private const string Coffee = "5814";
    private const string Bed = "7011";
    private const string Pharmacy = "5912";
    private const string Wood = "5211";
    private const string Electric = "5065";

    private const string Founder = NamedPeople.Founder;
    private const string Driver = "production-lead";
    private const string Sparks = "power-lead";
    private const string Builder = "infrastructure-lead";
    private const string Gone = NamedPeople.FormerOrganiser;

    private static readonly (string Category, int Account)[] Categories =
    [
        (Power, 62900117), (Infrastructure, 62900112), (Production, 62900118), (Canteen, 62900114), (Wellness, 62900116),
        (Creativity, 62900109), (Unsure, 62900115),
    ];

    /// <summary>On the bank's list, and not in the books yet.</summary>
    public const int NewestTopUp = -73;

    /// <summary>Money moved from the bank to the cards.</summary>
    public static readonly IReadOnlyList<(int Day, decimal Amount)> TopUps =
        [(-421, 1500m), (-393, 2000m), (-371, 800m), (-298, 400m), (-112, 500m), (-87, 600m), (NewestTopUp, 400m)];

    public static readonly IReadOnlyList<CardPlan> Paid =
    [
        new(-419, Gone, "Papelería Mina", Paper, 34.20m, Unsure, "Folders and labels"),
        new(-416, Founder, "Hostal Las Eras", Bed, 96.00m, Production, "Two rooms, visit to the site"),
        new(-415, Founder, "Gasolinera La Cruz", Fuel, 58.41m, Production, "Fuel, visit to the site"),
        new(-411, Gone, "Café Rondalla", Coffee, 23.60m, Unsure, "Coffee with the town council", Receipts: 0),
        new(-404, Sparks, "Cables y Luces", Electric, 212.75m, Power, "Adapters, 32 to 16 amps", Receipts: 2) { IsOnline = true },
        new(-398, Builder, "Ferretería Casa Julián", Tools, 143.18m, Infrastructure, "Ratchet straps and ground pegs"),
        new(-394, Driver, "Gasolinera La Cruz", Fuel, 71.30m, Production, "Fuel, first van"),
        new(-391, Builder, "Madera Viva", Wood, 188.00m, Infrastructure, "Planks for the welcome desk"),
        new(-388, Founder, "Telas Ginés", Cloth, 126.50m, Creativity, "Cloth for the flags"),
        new(-386, Driver, "Peaje Ebro Norte", Roads, 11.45m, Production, "Toll", Receipts: 0),
        new(-385, Driver, "Gasolinera La Cruz", Fuel, 83.02m, Production, "Fuel, two vans"),
        new(-383, Gone, "Supermercado El Molino", Food, 164.92m, Canteen, "First week of the build crew"),
        new(-381, Sparks, "Cables y Luces", Electric, 96.40m, Power, "Cable drums") { IsOnline = true },
        new(-379, Builder, "Ferretería Casa Julián", Tools, 62.35m, Infrastructure, "Screws, and gloves in every size"),
        new(-377, Gone, "Mercado de Abastos", Food, 211.08m, Canteen, "Vegetables for forty"),
        new(-374, Driver, "Gasolinera La Cruz", Fuel, 90.17m, Production, "Fuel"),
        new(-372, Founder, "Farmacia Plaza Mayor", Pharmacy, 74.85m, Wellness, "First-aid supplies", Receipts: 2),
        new(-370, Gone, "Supermercado El Molino", Food, 247.66m, Canteen, "Second week of the build crew"),
        new(-368, Sparks, "Gasolinera La Cruz", Fuel, 312.00m, Power, "Diesel for the generators"),
        new(-367, Founder, "Farmacia Plaza Mayor", Pharmacy, 41.10m, Wellness, "Sun cream, two litres"),
        new(-365, Driver, "Gasolinera La Cruz", Fuel, 66.60m, Production, "Fuel, town runs"),
        new(-363, Sparks, "Gasolinera La Cruz", Fuel, 298.40m, Power, "Diesel for the generators"),
        new(-362, Founder, "Supermercado El Molino", Food, 58.24m, Wellness, "Tea and biscuits"),
        new(-360, Gone, "Mercado de Abastos", Food, 176.35m, Canteen, "Fruit for the crew"),
        new(-357, Driver, "Gasolinera La Cruz", Fuel, 77.88m, Production, "Fuel, last vans home"),
        new(-354, Driver, "Lavadero Sol", "7542", 36.00m, Production, "The vans had to go back clean"),
        new(-341, Gone, "Papelería Mina", Paper, 18.75m, Unsure, "Boxes for lost property"),
        new(-296, Founder, "Café Rondalla", Coffee, 31.40m, Unsure, "Meeting to look back on the year"),
        new(-262, Founder, "Hostal Las Eras", Bed, 48.00m, Production, "One room, meeting the landowner"),
        new(-214, Sparks, "Cables y Luces", Electric, 54.90m, Power, "Battery tester") { IsOnline = true },

        new(-129, Founder, "Papelería Mina", Paper, 27.35m, Unsure, "Folders for the new year"),
        new(-118, Driver, "Hostal Las Eras", Bed, 102.00m, Production, "Two rooms, first visit to the site"),
        new(-117, Driver, "Gasolinera La Cruz", Fuel, 64.13m, Production, "Fuel, first visit to the site"),
        new(-110, Founder, "Strings & Lanterns Ltd", Cloth, 143.92m, Creativity, "Paper lanterns, forty") { IsOnline = true, Country = "GBR", Foreign = new Price("GBP", 12440) },
        new(-108, Builder, "Madera Viva", Wood, 236.40m, Infrastructure, "Wood for the new gate"),
        new(-104, Builder, "Madera Viva", Wood, -48.60m, Unsure, "Two planks were split"),
        new(-102, Sparks, "Cables y Luces", Electric, 187.20m, Power, "Connectors", Receipts: 2) { IsOnline = true },
        new(-98, Founder, "Telas Ginés", Cloth, 88.00m, Creativity, "Shade cloth samples"),
        new(-95, Driver, "Peaje Ebro Norte", Roads, 11.45m, Production, "Toll", Receipts: 0),
        new(-94, Driver, "Gasolinera La Cruz", Fuel, 59.77m, Production, "Fuel, second visit"),
        new(-90, Builder, "Ferretería Casa Julián", Tools, 74.95m, Infrastructure, "Tape measure and marking paint"),
        new(-86, Founder, "Café Rondalla", Coffee, 26.80m, Unsure, "Coffee with the new coordinators", Receipts: 0),
        new(-83, Sparks, "Gasolinera La Cruz", Fuel, 45.00m, Power, "Diesel, test of the small generator"),

        new(-79, Builder, "Ferretería Casa Julián", Tools, 118.60m, Infrastructure, "Two shovels and a pickaxe"),
        new(-78, Founder, "Farmacia Plaza Mayor", Pharmacy, 63.45m, Wellness, "First-aid course, materials"),
        new(-77, Founder, "Camisetas Norte", "5699", 152.00m, Unlinked, "Shirt samples in three colours") { IsOnline = true },
        new(-76, Driver, "Gasolinera La Cruz", Fuel, 70.21m, Category: null, "Fuel", Receipts: 0),
        new(-75, Driver, "Parking Delicias", "7523", 0.00m, Production, "Card check at the barrier", Receipts: 0),
        new(-75, Sparks, "Cables y Luces", Electric, 131.05m, PowerThisYear, "Lights for the test camp") { IsOnline = true },
        new(-75, Builder, "Droguería Pilar", "5912", 38.15m, "Dept - Leave No Trace", "Bin bags and litter pickers"),
        new(-74, Builder, "Madera Viva", Wood, 92.30m, InfrastructureThisYear, "More wood for the gate"),
        new(-72, Founder, "Imprenta Tipo Móvil", "2741", 47.20m, Creativity, "Invitations for the art meeting"),
    ];

    /// <summary>The last one, which the shop hasn't collected yet.</summary>
    private static readonly CardPlan Newest = new(-71, Builder, "Ferretería Casa Julián", Tools, 39.90m, Infrastructure, "Sandpaper and varnish");

    public static Task CatchUpAsync(World world) => world.Outside<PretendPleo>().WriteAsync(books =>
    {
        for (var day = books.DoneUntil ?? Start(books, world.Gate.PlusDays(TopUps[0].Day)); day < world.Today; day = day.PlusDays(1))
            Pay(books, world, day);
        books.DoneUntil = world.Today;
    });

    private static LocalDate Start(PleoBooks books, LocalDate first)
    {
        foreach (var (category, account) in Categories)
            books.Sort(category, account, category);
        books.Categories.Add(new Category(VendorIds.Of("pleo-category", 1), Unlinked));
        books.Categories.Add(new Category(CleaningUp, "Dept - Leave No Trace"));
        books.Codes.Add(new BookingCode(VendorIds.Of("pleo-code", 1), BookkeepingPlans.BankFees, "Servicios bancarios"));
        books.Codes.Add(new BookingCode(VendorIds.Of("pleo-code", 2), 62900113, "Dept - LNT"));
        books.Codes.Add(new BookingCode(VendorIds.Of("pleo-code", 3), 62900107, "Dept - City Planning") { IsArchived = true });
        foreach (var person in new[] { Founder, Driver, Sparks, Builder, Gone }.Select(PeopleScenes.Of))
            books.GiveCard(person.First, person.Last, code: null);
        return first;
    }

    private static void Pay(PleoBooks books, World world, LocalDate day)
    {
        CardEntry Buy(CardPlan plan) => new(At(day, 9 + Math.Abs(plan.Day) * 7 % 10, Math.Abs(plan.Day) * 13 % 60), "CARD_PURCHASE", plan.IsOnline ? "ONLINE" : "IN_STORE", (long)(-plan.Euros * 100))
        {
            HolderId = books.Holders.Single(h => string.Equals(h.Last, PeopleScenes.Of(plan.Holder).Last, StringComparison.Ordinal)).Id,
            CategoryId = plan.Category is null ? null : books.Categories.Single(c => string.Equals(c.Name, plan.Category, StringComparison.Ordinal)).Id,
            Shop = plan.Shop,
            ShopKind = plan.ShopKind,
            Country = plan.Country,
            Note = plan.Note,
            Foreign = plan.Foreign,
        };

        var before = Period.Between(world.Gate, day, PeriodUnits.Days).Days;
        foreach (var (_, amount) in TopUps.Where(t => t.Day == before))
            books.Add(new CardEntry(At(day, 8, 0), "WALLET", "LOAD", (long)(amount * 100)));
        foreach (var plan in Paid.Where(p => p.Day == before))
            books.Add(Buy(plan), plan.Receipts);

        // Pleo's own bill, and nobody has ever sorted it.
        if (day.Day == 2 && before > -420)
            books.Add(new CardEntry(At(day, 4, 0), "PLEO_INVOICE", "PLEO_INVOICE", -1210) { Shop = "Pleo", Note = "Five cards", CategoryId = books.Categories.Single(c => c.Name is Unsure).Id }, receipts: 1);

        switch (before)
        {
            case -300:
                books.Holders[^1].HasLeft = true;
                break;
            case -106:
                books.Add(Buy(new CardPlan(before, Driver, "Taxi Delicias", "4121", 18.30m, Production, "Paid it myself, the card was at home")) with { Family = "OUT_OF_POCKET", SubFamily = null }, receipts: 1);
                break;
            case -97:
                books.Add(new CardEntry(At(day, 3, 0), "ACCOUNT_ADJUSTMENT", null, 120) { Note = "Correction by Pleo" });
                break;
            case -80:
                // Somebody tidies up after the app had booked them.
                books.Entries.Single(e => e.Note is "Shade cloth samples").CategoryId = books.Categories.Single(c => c.Name is Infrastructure).Id;
                books.Entries.Single(e => e.Note is "Fuel, second visit").Amount = -6177;
                break;
            case -73:
                // The receipt turns up after the app had booked it without.
                books.Entries.Single(e => e.Note is "Coffee with the new coordinators").Receipts.Add(VendorIds.Of("pleo-late-receipt", 1));
                break;
            case -71:
                books.Add(Buy(Newest) with { IsPending = true });
                break;
        }
    }

    private static Instant At(LocalDate day, int hour, int minute) => day.At(new LocalTime(hour, minute)).InZoneLeniently(World.Zone).ToInstant();
}
