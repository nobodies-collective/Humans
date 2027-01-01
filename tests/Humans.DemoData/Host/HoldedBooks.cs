using JetBrains.Annotations;
using System.Globalization;
using NodaTime;

namespace Humans.DemoData.Host;

/// <summary>
/// The association's bookkeeping, as <see cref="PretendHolded"/> keeps it: a chart of accounts, contacts, supplier
/// bills, sales, a double-entry journal and the lines of its bank accounts. The app writes some of it; the story's bookkeeper
/// writes the rest. An entry that doesn't balance is refused.
/// </summary>
internal sealed class HoldedBooks
{
    public const int Vat = 47200021;
    public const int WithheldTax = 47510000;
    private const int YearResult = 12900000;

    /// <summary>Where a bill goes when nobody says where.</summary>
    private const int OtherServices = 62900000;

    /// <summary>Buyers without a name share this one.</summary>
    private const int Anybody = 43000000;

    public int LastId { get; set; }
    public int LastBill { get; set; }
    public int LastSale { get; set; }

    /// <summary>How often the app called in <see cref="CallsMonth"/>.</summary>
    public int Calls { get; set; }

    public YearMonth? CallsMonth { get; set; }

    /// <summary>The bookkeeper has entered everything before this day.</summary>
    public LocalDate? DoneUntil { get; set; }

    public List<LedgerAccount> Chart { get; init; } = [];
    public List<Contact> Contacts { get; init; } = [];
    public List<Bill> Bills { get; init; } = [];
    public List<Sale> Sales { get; init; } = [];
    public List<JournalEntry> Journal { get; init; } = [];
    public List<BankLine> BankLines { get; init; } = [];

    /// <summary>What a bank account held before its first line, for the accounts that report a balance.</summary>
    public Dictionary<string, decimal> BankOpenings { get; init; } = new(StringComparer.Ordinal);

    /// <summary>What Stripe calls everything that already has its line here.</summary>
    public HashSet<string> FedByStripe { get; init; } = new(StringComparer.Ordinal);

    public LedgerAccount Open(int number, string name, bool isArchived = false)
    {
        if (Chart.Exists(a => a.Number == number))
            throw new InvalidOperationException($"The books already have an account {number}.");
        var account = new LedgerAccount(NewId(), number, name) { IsArchived = isArchived };
        Chart.Add(account);
        return account;
    }

    public LedgerAccount AccountOf(int number) => Chart.Find(a => a.Number == number)
        ?? throw new InvalidOperationException($"The books have no account {number}.");

    /// <summary>Its creditor account opens with its first bill, as in Holded.</summary>
    public Contact Meet(string name, bool isMember = false, bool isClient = false)
    {
        var contact = new Contact(NewId(), name, isMember) { IsClient = isClient };
        Contacts.Add(contact);
        return contact;
    }

    public Contact ContactOf(string id) => Contacts.Find(c => string.Equals(c.Id, id, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"The books have no contact {id}.");

    public Bill Draft(Contact from, LocalDate date, string text, string? number, IReadOnlyList<BillRow> rows, string? notes = null, string? tag = null)
    {
        var bill = new Bill(NewId(), number ?? string.Create(CultureInfo.InvariantCulture, $"C{date.Year % 100:00}{++LastBill:0000}"), from.Id, date, text, [.. rows])
        {
            Notes = notes,
            Tags = tag is null ? [] : [tag],
        };
        Bills.Add(bill);
        return bill;
    }

    /// <summary>Books the bill. Its lines carry the text Holded makes up for them.</summary>
    public void Approve(Bill bill, Instant at)
    {
        if (bill.ApprovedAt is not null)
            throw new InvalidOperationException($"Bill {bill.Number} is already approved.");
        var contact = ContactOf(bill.ContactId);
        contact.Account ??= OpenCreditor(contact);
        bill.ApprovedAt = at;

        var text = $"Compra, {contact.Name}, {bill.Text}, {bill.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}";
        var lines = bill.Rows.Select(r => new EntryLine(r.Account ?? OtherServices, r.Net, 0, text)).ToList();
        if (bill.Tax != 0)
            lines.Add(new EntryLine(Vat, bill.Tax, 0, text));
        if (bill.Withheld != 0)
            lines.Add(new EntryLine(WithheldTax, 0, bill.Withheld, text));
        lines.Add(new EntryLine(contact.Account.Value, 0, bill.Total, text));
        bill.Entry = Enter(bill.Date, "purchase", lines).Number;
    }

    public BillPayment Pay(Bill bill, decimal amount, Treasury from, LocalDate date)
    {
        var contact = ContactOf(bill.ContactId);
        var payment = new BillPayment(NewId(), amount, date, from.Id);
        bill.Payments.Add(payment);
        var text = $"Purchase {bill.Number} {contact.Name}";
        payment.Entry = Enter(date, "payment",
        [
            new EntryLine(contact.Account ?? throw new InvalidOperationException($"Bill {bill.Number} isn't approved."), amount, 0, text),
            new EntryLine(from.Account, 0, amount, text),
        ]).Number;
        return payment;
    }

    /// <summary>Gives the sale its number and books it. A buyer's account opens with their first one.</summary>
    public void Approve(Sale sale, Instant at)
    {
        if (sale.ApprovedAt is not null)
            throw new InvalidOperationException($"Sale {sale.Number} is already approved.");
        sale.ApprovedAt = at;
        sale.Number = string.Create(CultureInfo.InvariantCulture, $"{(sale.IsReceipt ? "T" : "F")}{sale.Date.Year % 100:00}{++LastSale:0000}");
        var text = $"Venta {sale.Number}, {sale.Text}";
        var lines = new List<EntryLine> { new(DebtorOf(sale), sale.Total, 0, text) };
        lines.AddRange(sale.Rows.Where(r => sale.NetOf(r) != 0).Select(r => new EntryLine(r.Account, 0, sale.NetOf(r), text)));
        // Each rate of tax has its own account.
        lines.AddRange(sale.Rows.GroupBy(r => r.VatPercent).Where(g => g.Sum(sale.TaxOf) != 0)
            .Select(g => new EntryLine(47700000 + g.Key, 0, g.Sum(sale.TaxOf), text)));
        Enter(sale.Date, "invoice", lines);
    }

    /// <summary>The buyer pays.</summary>
    public void Pay(Sale sale, decimal amount, Treasury into, LocalDate date)
    {
        var payment = new BillPayment(NewId(), amount, date, into.Id);
        sale.Payments.Add(payment);
        payment.Entry = Move(date, into.Account, DebtorOf(sale), amount, $"Cobro {sale.Number}", "payment").Number;
    }

    /// <summary>Money from a buyer that belongs to no sale, or below zero back to them.</summary>
    public string Settle(Contact buyer, decimal amount, Treasury account, LocalDate date, string text)
    {
        var debtor = buyer.ClientAccount ??= OpenDebtor(buyer);
        return (amount > 0
            ? Move(date, account.Account, debtor, amount, text, "payment")
            : Move(date, debtor, account.Account, -amount, text, "payment")).Id;
    }

    /// <summary>With everything it wrote in the journal.</summary>
    public void Delete(Bill bill)
    {
        var numbers = bill.Payments.Select(p => p.Entry).Append(bill.Entry).OfType<int>().ToHashSet();
        Journal.RemoveAll(e => numbers.Contains(e.Number));
        Bills.RemoveAll(b => string.Equals(b.Id, bill.Id, StringComparison.Ordinal));
    }

    public JournalEntry Enter(LocalDate date, string type, IReadOnlyList<EntryLine> lines)
    {
        if (lines.Sum(l => l.Debit) != lines.Sum(l => l.Credit))
            throw new InvalidOperationException($"\"{lines[0].Text}\" doesn't balance.");
        foreach (var line in lines)
            AccountOf(line.Account);
        var entry = new JournalEntry(Journal.Count == 0 ? 1 : Journal[^1].Number + 1, NewId(), date, type, lines);
        Journal.Add(entry);
        return entry;
    }

    /// <summary>One amount from one account to another.</summary>
    public JournalEntry Move(LocalDate date, int debit, int credit, decimal amount, string text, string type = "entry") =>
        Enter(date, type, [new EntryLine(debit, amount, 0, text), new EntryLine(credit, 0, amount, text)]);

    public BankLine Statement(Treasury account, LocalDate date, decimal amount, string text, bool isMatched = false)
    {
        var line = new BankLine(NewId(), account.Id, date, amount, text) { Status = isMatched ? "reconciled" : "pending" };
        BankLines.Add(line);
        return line;
    }

    /// <summary>The bank says this is what the account holds after its newest line, and from now on says it on every
    /// line.</summary>
    public void SayBalance(Treasury account, decimal balance) => BankOpenings[account.Id] =
        balance - BankLines.Where(l => string.Equals(l.TreasuryId, account.Id, StringComparison.Ordinal)).Sum(l => l.Amount);

    /// <summary>Each line's balance after it, by line id; empty for an account that reports none.</summary>
    public Dictionary<string, decimal> BalancesAfter(string treasuryId)
    {
        var balances = new Dictionary<string, decimal>(StringComparer.Ordinal);
        if (!BankOpenings.TryGetValue(treasuryId, out var running))
            return balances;
        foreach (var line in BankLines.Where(l => string.Equals(l.TreasuryId, treasuryId, StringComparison.Ordinal)).OrderBy(l => l.Date))
            balances[line.Id] = running += line.Amount;
        return balances;
    }

    /// <summary>A line of an account that knows the second, as the one fed by Stripe does.</summary>
    public void Feed(Treasury account, Instant at, decimal amount, string text, bool isMatched) => BankLines.Add(
        new BankLine(NewId(), account.Id, at.InUtc().Date, amount, text) { Status = isMatched ? "reconciled" : "pending", At = at });

    /// <summary>What the chart says: an entry nobody confirmed yet isn't in it.</summary>
    public (decimal Debit, decimal Credit) TotalsOf(int account)
    {
        var lines = Journal.Where(e => !e.IsUnconfirmed).SelectMany(e => e.Lines).Where(l => l.Account == account).ToList();
        return (lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
    }

    /// <summary>Moves the year's result to equity, empties every account on 31 December and fills them again on 1 January.</summary>
    public void CloseYear(int year)
    {
        var last = new LocalDate(year, 12, 31);
        var result = BalancesUntil(last).Where(b => b.Account >= 60000000).ToList();
        Enter(last, "regularization", Reverse([.. result, (YearResult, -result.Sum(b => b.Balance))], "Asiento de regularización"));

        var balances = BalancesUntil(last);
        Enter(last, "closing", Reverse(balances, "Asiento de cierre"));
        Enter(last.PlusDays(1), "opening", Reverse([.. balances.Select(b => (b.Account, -b.Balance))], "Asiento de apertura"));
    }

    private List<(int Account, decimal Balance)> BalancesUntil(LocalDate day) =>
        [.. Journal.Where(e => e.Date <= day).SelectMany(e => e.Lines)
            .GroupBy(l => l.Account).Select(g => (Account: g.Key, Balance: g.Sum(l => l.Debit - l.Credit)))
            .Where(b => b.Balance != 0).OrderBy(b => b.Account)];

    private static List<EntryLine> Reverse(IReadOnlyList<(int Account, decimal Balance)> balances, string text) =>
        [.. balances.Select(b => new EntryLine(b.Account, Math.Max(0, -b.Balance), Math.Max(0, b.Balance), text))];

    private int OpenCreditor(Contact contact)
    {
        var first = contact.IsMember ? 41000001 : 40000001;
        var number = Chart.Where(a => a.Number / 1000000 == first / 1000000).Select(a => a.Number + 1).DefaultIfEmpty(first).Max();
        return Open(number, contact.Name).Number;
    }

    private int DebtorOf(Sale sale)
    {
        if (sale.ContactId is { } id)
            return ContactOf(id).ClientAccount ??= OpenDebtor(ContactOf(id));
        return Chart.Find(a => a.Number == Anybody)?.Number ?? Open(Anybody, "Clientes varios").Number;
    }

    private int OpenDebtor(Contact buyer) =>
        Open(Chart.Where(a => a.Number / 1000000 == 43).Select(a => a.Number).DefaultIfEmpty(Anybody).Max() + 1, buyer.Name).Number;

    public string NewId() => VendorIds.Of("holded", ++LastId);

    internal sealed record LedgerAccount(string Id, int Number, string Name)
    {
        public bool IsArchived { get; set; }
    }

    /// <summary>A member who is paid back has an account in the 410 series, a company one in the 400 series.</summary>
    internal sealed record Contact(string Id, string Name, bool IsMember)
    {
        public string Name { get; set; } = Name;
        public string? TradeName { get; set; }
        public string? TaxCode { get; set; }
        public string? Iban { get; set; }
        public string? Email { get; set; }
        public string? Street { get; set; }
        public string? City { get; set; }
        public string Country { get; set; } = "España";
        public int? Account { get; set; }

        /// <summary>Somebody who buys, with an account in the 430 series.</summary>
        public bool IsClient { get; init; }

        public int? ClientAccount { get; set; }
    }

    /// <summary>One thing on a bill. <paramref name="Net"/> is before tax, and <paramref name="Account"/> where it is booked.</summary>
    internal sealed record BillRow(string Text, decimal Net, int? Account)
    {
        public int VatPercent { get; init; }

        /// <summary>What a professional's bill leaves for the tax office.</summary>
        public int WithheldPercent { get; init; }
    }

    internal sealed record BillPayment(string Id, decimal Amount, LocalDate Date, string TreasuryId)
    {
        public int? Entry { get; set; }
    }

    internal sealed record Bill(string Id, string Number, string ContactId, LocalDate Date, string Text, List<BillRow> Rows)
    {
        public string? Notes { get; init; }
        public List<string> Tags { get; init; } = [];
        public Instant? ApprovedAt { get; set; }
        public int? Entry { get; set; }
        public List<BillPayment> Payments { get; init; } = [];

        /// <summary>Only written to the saved books, for whoever opens them.</summary>
        [UsedImplicitly(ImplicitUseKindFlags.Access)]
        public List<string> Files { get; init; } = [];

        public decimal Net => Rows.Sum(r => r.Net);
        public decimal Tax => Rows.Sum(r => Percent(r.Net, r.VatPercent));
        public decimal Withheld => Rows.Sum(r => Percent(r.Net, r.WithheldPercent));
        public decimal Total => Net + Tax - Withheld;
        public decimal Unpaid => Total - Payments.Sum(p => p.Amount);

        private static decimal Percent(decimal net, int percent) => Math.Round(net * percent / 100, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>One thing that was sold. <paramref name="Price"/> is for one, before tax.</summary>
    internal sealed record SaleRow(string Text, decimal Units, decimal Price, int VatPercent, int Account);

    /// <summary>An invoice, or a receipt when the buyer gave no details. It has no number until it is approved.</summary>
    internal sealed record Sale(string Id, bool IsReceipt, string? ContactId, LocalDate Date, string Text, List<SaleRow> Rows)
    {
        public string? Notes { get; init; }
        public List<string> Tags { get; init; } = [];
        public decimal DiscountPercent { get; init; }
        public string Number { get; set; } = "";
        public Instant? ApprovedAt { get; set; }
        public List<BillPayment> Payments { get; init; } = [];

        public decimal Net => Rows.Sum(NetOf);
        public decimal Tax => Rows.Sum(TaxOf);
        public decimal Total => Net + Tax;
        public decimal Unpaid => Total - Payments.Sum(p => p.Amount);

        public decimal NetOf(SaleRow row) => Cents(Discounted(row));

        // Holded takes the VAT before it rounds the net.
        public decimal TaxOf(SaleRow row) => Cents(Discounted(row) * row.VatPercent / 100);

        private decimal Discounted(SaleRow row) => row.Units * row.Price * (1 - DiscountPercent / 100);

        private static decimal Cents(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
    }

    internal sealed record EntryLine(int Account, decimal Debit, decimal Credit, string Text);

    internal sealed record JournalEntry(int Number, string Id, LocalDate Date, string Type, IReadOnlyList<EntryLine> Lines)
    {
        public bool IsChecked { get; set; }
        public bool IsUnconfirmed { get; set; }
    }

    /// <summary>A bank account in Holded, or what we have at Stripe, and the ledger account it is booked on.</summary>
    internal sealed record Treasury(string Id, int Account, string Name, bool IsGateway = false);

    internal sealed record BankLine(string Id, string TreasuryId, LocalDate Date, decimal Amount, string Text)
    {
        public required string Status { get; set; }

        /// <summary>When exactly, if the account knows.</summary>
        public Instant? At { get; init; }

        /// <summary>The bank sent the line without a date.</summary>
        public bool IsUndated { get; set; }
    }
}
