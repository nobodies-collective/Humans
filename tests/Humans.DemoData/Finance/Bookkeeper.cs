using System.Globalization;
using Humans.DemoData.Host;
using Humans.DemoData.Telling;
using NodaTime;
using static Humans.DemoData.Finance.BookkeepingPlans;
using static Humans.DemoData.Host.HoldedBooks;

namespace Humans.DemoData.Finance;

/// <summary>
/// The person who keeps the association's books in Holded, a few weeks behind everything that happens. They never use
/// the app: it reads what they wrote, their mistakes included.
/// </summary>
internal static class Bookkeeper
{
    /// <summary>The books go back to before the app.</summary>
    private const int FirstDay = -1100;

    private const string RentText = "Alquiler trastero";

    /// <summary>Enters everything from the day they stopped last time up to yesterday.</summary>
    public static async Task CatchUpAsync(World world)
    {
        var tills = new List<Till>();
        foreach (var (account, stripe, income, vat) in Tills)
        {
            var (movements, payouts) = await world.Outside<PretendStripe>().StatementAsync(stripe);
            tills.Add(new Till(account, income, vat, movements, payouts));
        }

        await world.Outside<PretendHolded>().WriteAsync(books =>
        {
            var from = books.DoneUntil ?? Start(books, new LocalDate(world.Gate.PlusDays(FirstDay).Year, 1, 1));
            for (var day = from; day < world.Today; day = day.PlusDays(1))
                Write(books, world, day, tills);
            books.DoneUntil = world.Today;
        });
    }

    private static LocalDate Start(HoldedBooks books, LocalDate first)
    {
        foreach (var (number, name) in Chart)
            books.Open(number, name);
        books.Open(Retired.Number, Retired.Name, isArchived: true);
        // Opened by mistake, put right, then deleted: its lines stay in the journal.
        const string mistake = "Cuenta creada por error";
        var deleted = books.Open(Deleted.Number, Deleted.Name);
        books.Move(first, Deleted.Number, Deleted.Number, 60m, mistake);
        books.Chart.Remove(deleted);
        var taxCode = 0;
        foreach (var supplier in Suppliers)
        {
            var contact = books.Meet(supplier.Name);
            contact.TradeName = supplier.TradeName;
            contact.City = supplier.City;
            // Too short for a real tax number.
            contact.TaxCode = string.Create(CultureInfo.InvariantCulture, $"B-{++taxCode:000}");
        }

        books.Meet(CardShops);

        const string text = "Saldos al empezar con Holded";
        books.Enter(first, "entry",
        [
            new(PretendHolded.Bank.Account, 9200m, 0, text), new(PretendHolded.Savings.Account, 4000m, 0, text), new(OwnTools, 3200m, 0, text),
            new(WornOff, 0, 640m, text), new(Fund, 0, 3000m, text), new(Earlier, 0, 12760m, text),
        ]);
        return first;
    }

    private static void Write(HoldedBooks books, World world, LocalDate day, IReadOnlyList<Till> tills)
    {
        Overheads(books, day);
        Taxes(books, day);
        if ((day.Month, day.Day) == (1, 12))
            books.CloseYear(day.Year - 1);

        foreach (var (_, amount) in OldTicketSales.Where(s => world.Gate.PlusDays(s.Day) == day))
            OldTickets(books, day, amount);
        foreach (var till in tills)
            Empty(books, world, day, till);
        foreach (var (on, amount) in CardSpending.TopUps.Where(t => world.Gate.PlusDays(t.Day) == day))
        {
            var isBooked = on != CardSpending.NewestTopUp;
            if (isBooked)
                books.Move(day, PretendHolded.Cards.Account, PretendHolded.Bank.Account, amount, "Recarga de tarjetas");
            books.Statement(PretendHolded.Bank, day, -amount, "TRANSF. PLEO RECARGA", isBooked);
        }

        Bills(books, world, day);
    }

    private static void Overheads(HoldedBooks books, LocalDate day)
    {
        var bank = PretendHolded.Bank.Account;
        switch (day.Day)
        {
            case 1:
                books.Enter(day, "entry", [new(Rent, 85m, 0, RentText), new(Vat, 17.85m, 0, RentText), new(bank, 0, 102.85m, RentText)]);
                books.Statement(PretendHolded.Bank, day, -102.85m, "RECIBO TRASTERO RIO GALLEGO", isMatched: true);
                break;
            case 3:
                var dues = 210m + day.Month * 10;
                books.Move(day, bank, Dues, dues, "Cuotas de socios");
                books.Statement(PretendHolded.Bank, day, dues, "REMESA CUOTAS SOCIOS", isMatched: true);
                break;
            case 5:
                books.Enter(day, "entry", [new(Servers, 24m, 0, "Servidores"), new(Vat, 5.04m, 0, "Servidores"), new(bank, 0, 29.04m, "Servidores")]);
                books.Statement(PretendHolded.Bank, day, -29.04m, "PAGO TARJETA SERVIDORES", isMatched: true);
                break;
            case 28:
                books.Move(day, BankFees, bank, 9.50m, "Mantenimiento de cuenta");
                books.Statement(PretendHolded.Bank, day, -9.50m, "COMISION MANTENIMIENTO", isMatched: true);
                break;
        }

        if ((day.Month, day.Day) == (5, 18))
            books.Move(day, bank, Gifts, 750m, "Donación, cena de primavera");
        if ((day.Month, day.Day) == (12, 31))
            books.Move(day, Wear, WornOff, 640m, "Amortización anual");
        if (day.Month % 3 == 0 && day.Day == 27)
        {
            var adviser = books.Contacts.Single(c => c.Name is Adviser);
            var bill = books.Draft(adviser, day, "Contabilidad e impuestos del trimestre", number: null, [new BillRow("Contabilidad e impuestos", 300m, Advisers) { VatPercent = 21, WithheldPercent = 15 }]);
            books.Approve(bill, At(day));
        }
        else if (day.Month % 3 == 1 && day.Day == 8 && books.Bills.Find(b => b.Rows[0].Account is Advisers && b.Unpaid > 0) is { } open)
        {
            Pay(books, open, open.Unpaid, day);
        }
    }

    /// <summary>Settled when a quarter is over, and paid on the 20th. More tax is paid than collected most quarters, and that comes back once a year.</summary>
    private static void Taxes(HoldedBooks books, LocalDate day)
    {
        var bank = PretendHolded.Bank.Account;
        if (day.Month % 3 == 1 && day.Day == 6)
        {
            var end = day.PlusDays(-day.Day);
            var lines = new List<EntryLine>();
            const string text = "Liquidación de IVA";
            foreach (var account in new[] { LowTaxCollected, TaxCollected, Vat })
            {
                var balance = Balance(books, account, end);
                if (balance != 0)
                    lines.Add(new EntryLine(account, Math.Max(0, -balance), Math.Max(0, balance), text));
            }

            var left = lines.Sum(l => l.Debit - l.Credit);
            if (left != 0)
                books.Enter(end, "entry", [.. lines, new EntryLine(left > 0 ? TaxToPay : TaxToGetBack, Math.Max(0, -left), Math.Max(0, left), text)]);
        }

        if (day.Month % 3 == 1 && day.Day == 20)
        {
            var end = day.PlusDays(-day.Day);
            foreach (var (account, text) in new[] { (TaxToPay, "Pago modelo 303"), (WithheldTax, "Pago modelo 111") })
            {
                var due = -Balance(books, account, end);
                if (due <= 0)
                    continue;
                books.Move(day, account, bank, due, text);
                books.Statement(PretendHolded.Bank, day, -due, $"AEAT {text.ToUpperInvariant()}", isMatched: true);
            }
        }

        if ((day.Month, day.Day) == (6, 14) && Balance(books, TaxToGetBack, new LocalDate(day.Year, 1, 1)) is > 0 and var back)
        {
            books.Move(day, bank, TaxToGetBack, back, "Devolución de IVA del año anterior");
            books.Statement(PretendHolded.Bank, day, back, "AEAT DEVOLUCION IVA", isMatched: true);
        }
    }

    private static void OldTickets(HoldedBooks books, LocalDate day, decimal amount)
    {
        const string text = "Entradas, taquilla antigua";
        var net = Math.Round(amount / 1.10m, 2);
        books.Enter(day, "entry", [new(OldTicketShop, amount, 0, text), new(TicketSales, 0, net, text), new(LowTaxCollected, 0, amount - net, text)]);
        books.Move(day.PlusDays(1), PretendHolded.Bank.Account, OldTicketShop, amount, "Transferencia taquilla antigua");
        books.Statement(PretendHolded.Bank, day.PlusDays(1), amount, "TRANSFERENCIA TAQUILLA", isMatched: true);
    }

    /// <summary>One entry a day for what a card account sold, one for what it cost, and one for each payout.</summary>
    private static void Empty(HoldedBooks books, World world, LocalDate day, Till till)
    {
        var name = books.AccountOf(till.Account).Name;
        var moved = till.Movements.Where(m => m.Currency is "eur" && m.At.InZone(World.Zone).Date == day).ToList();
        // The app books what the Store sells, once an order gets its invoice.
        if (till.Income is { } income)
            EnterSales(books, world, day, till, moved, income);

        var fees = (moved.Sum(m => m.Fee) - moved.Where(m => m.Type is "stripe_fee").Sum(m => m.Amount)) / 100m;
        if (fees != 0)
            books.Enter(day, "entry", [Side(CardFees, fees, $"{name}, comisiones"), Side(till.Account, -fees, $"{name}, comisiones")]);

        foreach (var payout in till.Payouts.Where(p => p.Failure is null && p.At.InZone(World.Zone).Date == day))
        {
            var amount = payout.Amount / 100m;
            books.Move(day, PretendHolded.Bank.Account, till.Account, amount, $"{name}, transferencia {payout.Id}");
            // Entered from Stripe's own list, but the bank never showed this one.
            if (!string.Equals(payout.Id, PretendStripe.TicketPayout(week: 65), StringComparison.Ordinal))
                books.Statement(PretendHolded.Bank, payout.ArrivesOn.InUtc().Date, amount, "STRIPE PAYMENTS EUROPE", isMatched: true);
        }
    }

    private static void EnterSales(HoldedBooks books, World world, LocalDate day, Till till, IReadOnlyList<StripeBooks.Movement> moved, int income)
    {
        var sold = moved.Where(m => m.Type is not ("payout" or "payout_failure" or "stripe_fee" or "reserve_transaction") && m.Category is not ("payout_minimum_balance_hold" or "payout_minimum_balance_release"))
            .Sum(m => m.Amount) / 100m;
        // Two seats for 76 euros, entered as 67, and nobody has noticed yet.
        if (till.Account == 44100002 && day == world.Gate.PlusDays(-80))
            sold -= 9m;
        if (sold == 0)
            return;

        var net = Math.Round(sold / (1 + till.VatPercent / 100m), 2);
        var text = $"{books.AccountOf(till.Account).Name}, ventas {day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
        books.Enter(day, "entry",
        [
            Side(till.Account, sold, text), Side(income, -net, text),
            Side(till.VatPercent == 10 ? LowTaxCollected : TaxCollected, net - sold, text),
        ]);
    }

    private static void Bills(HoldedBooks books, World world, LocalDate day)
    {
        foreach (var plan in BookkeepingPlans.Bills)
        {
            var date = world.Gate.PlusDays(plan.Day);
            if (date == day)
            {
                var account = plan.For is { } category ? CategoryAccount(books, category) : plan.Account;
                var bill = books.Draft(books.Contacts.First(c => string.Equals(c.Name, plan.From, StringComparison.Ordinal)), day, plan.Text, number: null,
                    [new BillRow(plan.Text, plan.Net, account) { VatPercent = plan.Vat, WithheldPercent = plan.Withheld }], tag: plan.Tag);
                if (!plan.IsDraft)
                    books.Approve(bill, At(day));
            }
            else if (plan.PaidAfter is { } days && date.PlusDays(days) == day)
            {
                var bill = books.Bills.Single(b => b.Date == date && string.Equals(b.Text, plan.Text, StringComparison.Ordinal));
                Pay(books, bill, plan.Paid ?? bill.Total, day);
            }
        }

        if (day == world.Gate.PlusDays(-80))
        {
            // Money sent before there was a bill.
            var cranes = books.Contacts.Single(c => c.Name is Cranes);
            books.Move(day, cranes.Account!.Value, PretendHolded.Bank.Account, 500m, "Anticipo grúa");
            books.Statement(PretendHolded.Bank, day, -500m, "TRANSF. GRUAS PARDINA ANTICIPO", isMatched: true);
        }
    }

    /// <summary>The newest one: every year's budget has its own accounts.</summary>
    private static int CategoryAccount(HoldedBooks books, string category) =>
        books.Chart.Where(a => a.Name.EndsWith($" / {category}", StringComparison.Ordinal)).Max(a => a.Number);

    private static void Pay(HoldedBooks books, Bill bill, decimal amount, LocalDate day)
    {
        books.Pay(bill, amount, PretendHolded.Bank, day);
        books.Statement(PretendHolded.Bank, day, -amount, $"TRANSF. {books.ContactOf(bill.ContactId).Name.ToUpperInvariant()}", isMatched: true);
    }

    private static decimal Balance(HoldedBooks books, int account, LocalDate day) =>
        books.Journal.Where(e => e.Date <= day).SelectMany(e => e.Lines).Where(l => l.Account == account).Sum(l => l.Debit - l.Credit);

    private static EntryLine Side(int account, decimal amount, string text) => new(account, Math.Max(0, amount), Math.Max(0, -amount), text);

    private static Instant At(LocalDate day) => day.At(new LocalTime(17, 0)).InZoneLeniently(World.Zone).ToInstant();

    /// <summary>A card account in Holded, and what Stripe says happened on it.</summary>
    private sealed record Till(int Account, int? Income, int VatPercent, IReadOnlyList<StripeBooks.Movement> Movements, IReadOnlyList<StripeBooks.Payout> Payouts);
}
