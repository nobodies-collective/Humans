using System.Globalization;
using NodaTime;

namespace Humans.DemoData.Host;

/// <summary>
/// The association's bookkeeping, as <see cref="PretendHolded"/> keeps it: a chart of accounts, contacts, supplier
/// bills, a double-entry journal and the lines of its bank accounts. The app writes some of it; the story's bookkeeper
/// writes the rest. An entry that doesn't balance is refused.
/// </summary>
internal sealed class HoldedBooks
{
    public const int Vat = 47200021;
    public const int WithheldTax = 47510000;
    private const int YearResult = 12900000;

    /// <summary>Where a bill goes when nobody says where.</summary>
    private const int OtherServices = 62900000;

    public int LastId { get; set; }
    public int LastBill { get; set; }

    /// <summary>How often the app called in <see cref="CallsMonth"/>.</summary>
    public int Calls { get; set; }

    public YearMonth? CallsMonth { get; set; }

    /// <summary>The bookkeeper has entered everything before this day.</summary>
    public LocalDate? DoneUntil { get; set; }

    public List<Account> Chart { get; init; } = [];
    public List<Contact> Contacts { get; init; } = [];
    public List<Bill> Bills { get; init; } = [];
    public List<Entry> Journal { get; init; } = [];
    public List<BankLine> BankLines { get; init; } = [];

    public Account Open(int number, string name, bool isArchived = false)
    {
        if (Chart.Exists(a => a.Number == number))
            throw new InvalidOperationException($"The books already have an account {number}.");
        var account = new Account(NewId(), number, name) { IsArchived = isArchived };
        Chart.Add(account);
        return account;
    }

    public Account AccountOf(int number) => Chart.Find(a => a.Number == number)
        ?? throw new InvalidOperationException($"The books have no account {number}.");

    /// <summary>Its creditor account opens with its first bill, as in Holded.</summary>
    public Contact Meet(string name, bool isMember = false)
    {
        var contact = new Contact(NewId(), name, isMember);
        Contacts.Add(contact);
        return contact;
    }

    public Contact ContactOf(string id) => Contacts.Find(c => string.Equals(c.Id, id, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"The books have no contact {id}.");

    public Bill BillOf(string id) => Bills.Find(b => string.Equals(b.Id, id, StringComparison.Ordinal))
        ?? throw new InvalidOperationException($"The books have no bill {id}.");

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

    /// <summary>With everything it wrote in the journal.</summary>
    public void Delete(Bill bill)
    {
        var numbers = bill.Payments.Select(p => p.Entry).Append(bill.Entry).OfType<int>().ToHashSet();
        Journal.RemoveAll(e => numbers.Contains(e.Number));
        Bills.Remove(bill);
    }

    public Entry Enter(LocalDate date, string type, IReadOnlyList<EntryLine> lines)
    {
        if (lines.Sum(l => l.Debit) != lines.Sum(l => l.Credit))
            throw new InvalidOperationException($"\"{lines[0].Text}\" doesn't balance.");
        foreach (var line in lines)
            AccountOf(line.Account);
        var entry = new Entry(Journal.Count == 0 ? 1 : Journal[^1].Number + 1, NewId(), date, type, lines);
        Journal.Add(entry);
        return entry;
    }

    /// <summary>One amount from one account to another.</summary>
    public Entry Move(LocalDate date, int debit, int credit, decimal amount, string text, string type = "entry") =>
        Enter(date, type, [new EntryLine(debit, amount, 0, text), new EntryLine(credit, 0, amount, text)]);

    public BankLine Statement(Treasury account, LocalDate date, decimal amount, string text, bool isMatched = false)
    {
        var line = new BankLine(NewId(), account.Id, date, amount, text) { Status = isMatched ? "reconciled" : "pending" };
        BankLines.Add(line);
        return line;
    }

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

    private string NewId() => VendorIds.Of("holded", ++LastId);

    internal sealed record Account(string Id, int Number, string Name)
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
        public string? Phone { get; set; }
        public string? Street { get; set; }
        public string? City { get; set; }
        public int? Account { get; set; }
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
        public List<string> Files { get; init; } = [];

        public decimal Net => Rows.Sum(r => r.Net);
        public decimal Tax => Rows.Sum(r => Percent(r.Net, r.VatPercent));
        public decimal Withheld => Rows.Sum(r => Percent(r.Net, r.WithheldPercent));
        public decimal Total => Net + Tax - Withheld;
        public decimal Unpaid => Total - Payments.Sum(p => p.Amount);

        private static decimal Percent(decimal net, int percent) => Math.Round(net * percent / 100, 2, MidpointRounding.AwayFromZero);
    }

    internal sealed record EntryLine(int Account, decimal Debit, decimal Credit, string Text);

    internal sealed record Entry(int Number, string Id, LocalDate Date, string Type, IReadOnlyList<EntryLine> Lines)
    {
        public bool IsChecked { get; set; }
        public bool IsUnconfirmed { get; set; }
    }

    /// <summary>A bank account in Holded, and the ledger account it is booked on.</summary>
    internal sealed record Treasury(string Id, int Account);

    internal sealed record BankLine(string Id, string TreasuryId, LocalDate Date, decimal Amount, string Text)
    {
        public required string Status { get; set; }

        /// <summary>The bank sent the line without a date.</summary>
        public bool IsUndated { get; set; }
    }
}
