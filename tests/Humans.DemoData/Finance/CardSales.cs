using Humans.DemoData.Host;
using Humans.DemoData.People;
using Humans.DemoData.Telling;
using NodaTime;
using static Humans.DemoData.Host.StripeBooks;

namespace Humans.DemoData.Finance;

/// <summary>
/// What the association sells by card outside the app: seats on the bus, ice at the event, and what barrios pay for.
/// Tickets are the ticket shop's.
/// </summary>
internal static class CardSales
{
    private const int IceSalesADay = 120;

    /// <summary>Stripe holds money back until the bus has driven. Money is in cents.</summary>
    private const long BusReserve = 40000;

    /// <summary>What the ice stand always leaves at Stripe.</summary>
    private const long IceFloat = 5000;

    private static readonly int[] IcePrices = [300, 500, 500, 1000, 1500, 300];

    /// <summary>What a barrio paid, in cents. One of them pays in pounds.</summary>
    private static readonly (int Day, string Barrio, string What, long Amount, string Currency)[] BarrioPayments =
    [
        (-405, "Los Grillos", "water and half a container", 64000, "eur"),
        (-402, "Kamp Kompost", "power and water", 118500, "eur"),
        (-399, "The Slow Club", "container, first half", 42000, "gbp"),
        (-396, "Casa Mandarina", "power, 32 amps", 142000, "eur"),
        (-394, "Le Petit Désordre", "water", 31000, "eur"),
        (-389, "La Siesta Eterna", "power, water and a container", 186000, "eur"),
        (-384, "Nube Nueve", "half a container", 45000, "eur"),
        (-381, "Kamp Kompost", "ice for the week", 21000, "eur"),
        (-376, "Barrio Luciérnaga", "power, 16 amps", 78000, "eur"),
        (-88, "Los Grillos", "deposit", 45000, "eur"),
        (-86, "La Siesta Eterna", "deposit", 60000, "eur"),
        (-83, "Kamp Kompost", "deposit", 60000, "eur"),
        (-78, "Nube Nueve", "deposit", 30000, "eur"),
        (-72, "Casa Mandarina", "deposit", 60000, "eur"),
    ];

    public static Task CatchUpAsync(World world) => world.Outside<PretendStripe>().WriteAsync(books =>
    {
        for (var day = books.DoneUntil ?? world.Gate.PlusDays(-470); day < world.Today; day = day.PlusDays(1))
        {
            var before = Period.Between(world.Gate, day, PeriodUnits.Days).Days;
            SellSeats(books, world, day, before);
            SellIce(books, world, day);
            foreach (var paid in BarrioPayments.Where(p => p.Day == before))
                books.Sell(PretendStripe.Store, At(day, 12), paid.Amount, $"{paid.Barrio}: {paid.What}", paid.Barrio, currency: paid.Currency);
            if (day.DayOfWeek is IsoDayOfWeek.Thursday && before < -300)
                books.PayOut(PretendStripe.Store, At(day, 5));
            if (before == -76)
                books.PayOut(PretendStripe.Store, At(day, 11), isAutomatic: false);
        }

        books.DoneUntil = world.Today;
    });

    /// <summary>Two seasons. The second has just begun.</summary>
    private static void SellSeats(StripeBooks books, World world, LocalDate day, int before)
    {
        if (before is (>= -460 and < -366) or (>= -92 and < -70) && -before * 17 % 23 < 12)
        {
            var buyer = Crowd.All[-before * 29 % Crowd.All.Count];
            var seats = before % 5 == 0 ? 2 : 1;
            books.Sell(PretendStripe.Buses, At(day, 9 + -before % 11), seats * 3800,
                seats == 1 ? "Bus seat, Barcelona to Elsewhere and back" : "Two bus seats, Barcelona to Elsewhere and back", $"{buyer.First} {buyer.Last}", buyer.Email);
        }

        Movement Seat(int bought) => books.Movements.Last(m => m.Account is PretendStripe.Buses && m.Type is "charge" && m.At < At(world.Gate.PlusDays(bought), 0));
        switch (before)
        {
            case -440 or -84:
                books.HoldBack(PretendStripe.Buses, At(day, 6), BusReserve, At(world.Gate.PlusDays(before == -440 ? -355 : 10), 0));
                break;
            case -400:
                books.Refund(Seat(-405), At(day, 13), 3800, "Bus seat, cannot come");
                break;
            case -392:
                books.Dispute(Seat(-412), At(day, 7));
                break;
        }

        if (day.DayOfWeek is IsoDayOfWeek.Monday && books.PayOut(PretendStripe.Buses, At(day, 5)) is { } payout && before is <= -420 and > -427)
            books.Bounce(payout, At(day.PlusDays(1), 5), "The bank account number was wrong.");
    }

    private static void SellIce(StripeBooks books, World world, LocalDate day)
    {
        var open = Period.Between(world.LastGate, day, PeriodUnits.Days).Days;
        if (open is >= 0 and < 7)
        {
            for (var sale = 0; sale < IceSalesADay; sale++)
                books.Sell(PretendStripe.Ice, At(day, 7) + Duration.FromMinutes(sale * 6 + open), IcePrices[(sale * 7 + open) % IcePrices.Length], "Ice");
        }

        if (open == 6)
            books.Charge(PretendStripe.Ice, At(day, 21), 1900, "Card reader rental");
        if (open is >= 4 and < 14)
            books.PayOut(PretendStripe.Ice, At(day, 23), IceFloat);
    }

    private static Instant At(LocalDate day, int hour) => day.At(new LocalTime(hour, 0)).InUtc().ToInstant();
}
