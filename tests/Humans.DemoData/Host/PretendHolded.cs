using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Hosting;
using NodaTime;
using NodaTime.Text;
using static Humans.DemoData.Host.HoldedBooks;

namespace Humans.DemoData.Host;

/// <summary>
/// Stands in for Holded, the association's bookkeeping program, at the address the app calls. The books themselves are
/// <see cref="HoldedBooks"/>.
/// </summary>
internal sealed class PretendHolded(IHostEnvironment files, IClock clock) : PretendVendor<HoldedBooks>("holded", files)
{
    /// <summary>The bank account the association pays from.</summary>
    public static readonly Treasury Bank = new("5f3a1c9e7b2d4a6800c1d2e3", 57200001, "Cuenta corriente");

    public static readonly Treasury Savings = new("5f3a1c9e7b2d4a6800c1d2e4", 57200002, "Cuenta de ahorro");

    /// <summary>The payment cards.</summary>
    public static readonly Treasury Cards = new("5f3a1c9e7b2d4a6800c1d2e5", 57200003, "Pleo");

    /// <summary>What the Store has at Stripe. Holded fills its lines from there.</summary>
    public static readonly Treasury StoreTill = new("5f3a1c9e7b2d4a6800c1d2e6", 44100003, "Stripe - Tienda", IsGateway: true);

    /// <summary>What it answers when the app wants to make a bill, until the story clears it.</summary>
    public (HttpStatusCode Status, string Message)? BillTrouble { get; set; }

    /// <summary>It doesn't answer when the app ties payments to a line of the bank, until the story clears it.</summary>
    public bool IsMatchingDown { get; set; }

    protected override Task<HttpResponseMessage?> AnswerAsync(HoldedBooks books, VendorCall call) => Task.FromResult(Answer(books, call));

    private HttpResponseMessage? Answer(HoldedBooks books, VendorCall call)
    {
        var month = clock.GetCurrentInstant().InUtc().Date.ToYearMonth();
        if (books.CallsMonth != month)
            (books.CallsMonth, books.Calls) = (month, 0);
        books.Calls++;
        // Every address starts with /api/v2.
        return (call.Method, call.Path[2..]) switch
        {
            ("GET", ["usage"]) => Ok(new { period = YearMonthPattern.Iso.Format(month), usage = books.Calls }),
            ("GET", ["accounting-accounts"]) => Page(call, books.Chart.Where(a => a.IsArchived == (call["archived"] is "true")).OrderBy(a => a.Number).Select(a => ShowAccount(books, a))),
            ("GET", ["expenses-accounts"]) => Page(call, books.Chart.Where(a => a.Number / 1000000 == 62).Select(a => new { id = a.Id, account_num = a.Number })),
            ("POST", ["expenses-accounts"]) => Ok(new { id = books.Open(Number(call.Body, "account_num"), Text(call.Body, "name")).Id }),
            ("GET", ["ledger-entries"]) => ShowJournal(books, call),
            ("POST", ["ledger-entries"]) => Ok(new { id = Enter(books, call.Body!).Id }),
            ("GET", ["contacts"]) => Page(call, books.Contacts.Select(c => ShowContact(books, c))),
            ("POST", ["contacts"]) => Ok(new { id = Meet(books, call.Body!).Id }),
            (_, ["contacts", var id]) => OneContact(books, call, id),
            ("GET", ["purchases"]) => Page(call, books.Bills.Select(b => ShowBill(books, b))),
            ("POST", ["purchases"]) => BillTrouble is { } trouble ? Refuse(trouble.Status, trouble.Message) : Ok(new { id = Draft(books, call.Body!).Id }),
            (_, ["purchases", var id, .. var rest]) => OneBill(books, call, id, rest),
            ("GET", ["invoices" or "sales-receipts"]) => Page(call, books.Sales.Where(s => s.IsReceipt == IsReceipts(call)).Select(ShowSale)),
            ("POST", ["invoices" or "sales-receipts"]) => Ok(new { id = Sell(books, call.Body!, IsReceipts(call)).Id }),
            (_, ["invoices" or "sales-receipts", var id, .. var rest]) => OneSale(books, call, id, rest),
            ("POST", ["payments"]) => Ok(new { id = Settle(books, call.Body!) }),
            ("GET", ["treasury", "accounts"]) => Page(call, Accounts.Select(t => new
            {
                id = t.Id,
                name = t.Name,
                type = t.IsGateway ? "gateway" : "bank",
                archived = false,
                accounting_account_number = t.Account,
            })),
            ("GET", ["treasury", "accounts", var id, "bank-movements"]) => ShowBankLines(books, call, id),
            ("POST", ["treasury", "accounts", _, "bank-movements", var id, "reconcile"]) =>
                IsMatchingDown ? Refuse(HttpStatusCode.ServiceUnavailable, "Service unavailable") : Match(books, id),
            _ => null,
        };
    }

    private static HttpResponseMessage? OneContact(HoldedBooks books, VendorCall call, string id)
    {
        if (books.Contacts.Find(c => string.Equals(c.Id, id, StringComparison.Ordinal)) is not { } contact)
            return Refuse(HttpStatusCode.NotFound, "Contact not found");
        switch (call.Method)
        {
            case "GET":
                return Ok(ShowContact(books, contact));
            case "PUT":
                contact.Name = Text(call.Body, "name");
                contact.Iban = Optional(call.Body, "iban");
                contact.Account = call.Body!["supplier_record"]?.GetValue<int>();
                return Ok(new { id });
            case "DELETE" when contact.Account is null:
                books.Contacts.Remove(contact);
                return Ok(new { id });
            case "DELETE":
                return Refuse(HttpStatusCode.BadRequest, "Contact has documents");
            default:
                return null;
        }
    }

    private HttpResponseMessage? OneBill(HoldedBooks books, VendorCall call, string id, string[] rest)
    {
        if (books.Bills.Find(b => string.Equals(b.Id, id, StringComparison.Ordinal)) is not { } bill)
            return Refuse(HttpStatusCode.NotFound, "Document not found");
        switch (call.Method, rest)
        {
            case ("GET", []):
                return Ok(ShowBill(books, bill, isWhole: true));
            case ("DELETE", []):
                books.Delete(bill);
                return Ok(new { id });
            case ("POST", ["approve"]) when bill.ApprovedAt is not null:
                return Refuse(HttpStatusCode.BadRequest, "Document already approved");
            case ("POST", ["approve"]):
                books.Approve(bill, clock.GetCurrentInstant());
                return Ok(new { id });
            case ("POST", ["attachments"]):
                bill.Files.Add(((MultipartFormDataContent)call.Request.Content!).Single().Headers.ContentDisposition!.FileName!.Trim('"'));
                return Ok(new { id });
            case ("POST", ["payments"]):
                books.Pay(bill, Amount(call.Body, "amount"), TreasuryOf(call.Body, "treasury_id"), Day(call.Body, "date"));
                return Ok(new { status = 1 });
            default:
                return null;
        }
    }

    private HttpResponseMessage? OneSale(HoldedBooks books, VendorCall call, string id, string[] rest)
    {
        if (books.Sales.Find(s => string.Equals(s.Id, id, StringComparison.Ordinal)) is not { } sale)
            return Refuse(HttpStatusCode.NotFound, "Document not found");
        switch (call.Method, rest)
        {
            case ("GET", []):
                return Ok(ShowSale(sale));
            case ("GET", ["pdf"]):
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(PaperReceipt.Print("Asociación Elsewhere", sale.Date,
                        [.. sale.Rows.Select(r => ($"{Plain(r.Units)} x {r.Text}", sale.NetOf(r) + sale.TaxOf(r)))],
                        $"{(sale.IsReceipt ? "FACTURA SIMPLIFICADA" : "FACTURA")} {sale.Number}")),
                };
            case ("POST", ["approve"]) when sale.ApprovedAt is not null:
                return Refuse(HttpStatusCode.BadRequest, "Document already approved");
            case ("POST", ["approve"]):
                books.Approve(sale, clock.GetCurrentInstant());
                return Ok(new { id });
            case ("POST", ["send"]):
                return Ok(new { id });
            case ("POST", ["payments"]):
                books.Pay(sale, Amount(call.Body, "amount"), TreasuryOf(call.Body, "treasury_id"), Day(call.Body, "date"));
                return Ok(new { status = 1 });
            default:
                return null;
        }
    }

    private static HttpResponseMessage ShowJournal(HoldedBooks books, VendorCall call)
    {
        var (from, until) = Period(call);
        int? account = call["account"] is { } number ? int.Parse(number, CultureInfo.InvariantCulture) : null;
        return Page(call, books.Journal.Where(e => e.Date >= from && e.Date < until).OrderBy(e => e.Date).ThenBy(e => e.Number)
            .SelectMany(e => e.Lines.Select((l, i) => (Entry: e, Line: l, Number: i + 1)))
            .Where(l => account is null || l.Line.Account == account)
            .Select(l => new
            {
                entry_number = l.Entry.Number,
                line = l.Number,
                date = l.Entry.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                account = l.Line.Account,
                debit = Money(l.Line.Debit),
                credit = Money(l.Line.Credit),
                type = l.Entry.Type,
                description = l.Line.Text,
                id = l.Entry.Id,
                @checked = l.Entry.IsChecked,
            }));
    }

    private static HttpResponseMessage? ShowBankLines(HoldedBooks books, VendorCall call, string account)
    {
        if (Accounts.All(t => !string.Equals(t.Id, account, StringComparison.Ordinal)))
            return null;
        var (from, until) = Period(call);
        var balances = books.BalancesAfter(account);
        return Page(call, books.BankLines
            .Where(l => string.Equals(l.TreasuryId, account, StringComparison.Ordinal) && l.Date >= from && l.Date < until)
            .Select(l => new
            {
                id = l.Id,
                booking_date = l.IsUndated ? "" : Second.Format(l.At ?? l.Date.AtMidnight().InUtc().ToInstant()),
                value_date = l.IsUndated ? "" : Second.Format(l.Date.AtMidnight().InUtc().ToInstant()),
                amount = Money(l.Amount),
                balance = balances.TryGetValue(l.Id, out var balance) ? Money(balance) : null,
                reconciled_amount = Money(string.Equals(l.Status, "reconciled", StringComparison.Ordinal) ? l.Amount : 0m),
                description = l.Text,
                status = l.Status,
            }));
    }

    private static HttpResponseMessage Match(HoldedBooks books, string id)
    {
        if (books.BankLines.Find(l => string.Equals(l.Id, id, StringComparison.Ordinal)) is not { } line)
            return Refuse(HttpStatusCode.NotFound, "Movement not found");
        line.Status = "reconciled";
        return Ok(new { id });
    }

    private static JournalEntry Enter(HoldedBooks books, JsonNode body) => books.Enter(Day(body, "date"), "entry",
        [.. body["lines"]!.AsArray().Select(l => new EntryLine(Number(l, "account"), Amount(l, "debit"), Amount(l, "credit"), Text(l, "description")))]);

    private static Contact Meet(HoldedBooks books, JsonNode body)
    {
        var contact = books.Meet(Text(body, "name"), isMember: Optional(body, "type") is "creditor", isClient: Optional(body, "type") is "client");
        contact.TradeName = Optional(body, "trade_name");
        contact.TaxCode = Optional(body, "code");
        contact.Iban = Optional(body, "iban");
        contact.Email = Optional(body, "email");
        if (body["bill_address"] is { } address)
        {
            contact.Street = Optional(address, "address");
            if (Optional(address, "country_code") is { Length: 2 } country)
                contact.Country = new RegionInfo(country).NativeName;
        }

        return contact;
    }

    /// <summary>The app sends no tax: a member is paid back what they paid.</summary>
    private static Bill Draft(HoldedBooks books, JsonNode body) => books.Draft(
        books.ContactOf(Text(body, "contact_id")), Day(body, "date"), Text(body, "description"), Optional(body, "number"),
        [.. body["items"]!.AsArray().Select(i => i!["taxes"] is JsonArray { Count: > 0 }
            ? throw new NotSupportedException("The demo's Holded was sent a bill with tax.")
            : new BillRow(Text(i, "name"), i["price"]!.GetValue<decimal>(),
                books.Chart.Single(a => string.Equals(a.Id, Text(i, "account"), StringComparison.Ordinal)).Number))],
        Optional(body, "notes"));

    private static Sale Sell(HoldedBooks books, JsonNode body, bool isReceipt)
    {
        var sale = new Sale(books.NewId(), isReceipt, Optional(body, "contact_id"), Day(body, "date"), Text(body, "description"),
            [.. body["items"]!.AsArray().Select(i => new SaleRow(Text(i, "name"), i!["units"]!.GetValue<decimal>(), i["price"]!.GetValue<decimal>(),
                // Its name for a rate, like s_iva_21.
                int.Parse(i["taxes"]!.AsArray().Single()!.GetValue<string>()["s_iva_".Length..], CultureInfo.InvariantCulture),
                books.Chart.Single(a => string.Equals(a.Id, Text(i, "account"), StringComparison.Ordinal)).Number))])
        {
            Notes = Optional(body, "notes"),
            // Holded strips the hyphens.
            Tags = [.. body["tags"]!.AsArray().Select(t => t!.GetValue<string>().Replace("-", "", StringComparison.Ordinal))],
            DiscountPercent = body["discount"]?.GetValue<decimal>() ?? 0,
        };
        books.Sales.Add(sale);
        return sale;
    }

    private static string Settle(HoldedBooks books, JsonNode body) => books.Settle(books.ContactOf(Text(body, "contact_id")),
        Text(body, "type") is "collection" ? Amount(body, "amount") : -Amount(body, "amount"),
        TreasuryOf(body, "bank_account_id"), Day(body, "date"), Text(body, "description"));

    private static bool IsReceipts(VendorCall call) => call.Path[2] is "sales-receipts";

    private static object ShowAccount(HoldedBooks books, LedgerAccount account)
    {
        var (debit, credit) = books.TotalsOf(account.Number);
        return new
        {
            id = account.Id,
            number = account.Number,
            name = account.Name,
            group = account.Number.ToString(CultureInfo.InvariantCulture)[..1],
            debit = Money(debit),
            credit = Money(credit),
            balance = Money(debit - credit),
            archived = account.IsArchived,
        };
    }

    /// <summary>A record that isn't there is an empty list, as Holded has it.</summary>
    private static object ShowContact(HoldedBooks books, Contact contact) => new
    {
        id = contact.Id,
        name = contact.Name,
        trade_name = contact.TradeName,
        code = contact.TaxCode,
        iban = contact.Iban,
        email = contact.Email,
        phone = (string?)null,
        mobile = (string?)null,
        type = contact.IsClient ? "client" : contact.IsMember ? "creditor" : "supplier",
        supplier_record = ShowRecord(books, contact.Account),
        client_record = ShowRecord(books, contact.ClientAccount),
        extra_emails = Array.Empty<string>(),
        bill_address = new { address = contact.Street, city = contact.City, country = contact.Street is null ? null : contact.Country },
    };

    private static object ShowRecord(HoldedBooks books, int? account) =>
        account is { } number ? new { num = number, name = books.AccountOf(number).Name } : Array.Empty<string>();

    private static object ShowBill(HoldedBooks books, Bill bill, bool isWhole = false) => new
    {
        id = bill.Id,
        document_number = bill.Number,
        contact_id = bill.ContactId,
        contact_name = books.ContactOf(bill.ContactId).Name,
        description = bill.Text,
        date = LocalDatePattern.Iso.Format(bill.Date),
        subtotal = Money(bill.Net),
        tax = Money(bill.Tax),
        total = Money(bill.Total),
        payments_pending = Money(bill.Unpaid),
        draft = bill.ApprovedAt is null,
        currency = "eur",
        tags = bill.Tags,
        lines = bill.Rows.Select(r => new { name = r.Text, account = r.Account is { } account ? books.AccountOf(account).Id : null, tags = Array.Empty<string>() }),
        approved_at = bill.ApprovedAt is { } at ? InstantPattern.General.Format(at) : null,
        // Its list of bills leaves these two out.
        notes = isWhole ? bill.Notes : null,
        payments_detail = isWhole ? bill.Payments.Select(ShowPayment) : null,
    };

    private static object ShowSale(Sale sale) => new
    {
        id = sale.Id,
        document_number = sale.Number,
        contact_id = sale.ContactId,
        description = sale.Text,
        date = LocalDatePattern.Iso.Format(sale.Date),
        subtotal = Money(sale.Net),
        tax = Money(sale.Tax),
        total = Money(sale.Total),
        payments_pending = Money(sale.Unpaid),
        draft = sale.ApprovedAt is null,
        currency = "eur",
        notes = sale.Notes,
        tags = sale.Tags,
        // A line's own tax is "0" whatever its rate.
        lines = sale.Rows.Select(r => new { name = r.Text, units = Plain(r.Units), price = Money(r.Price), tax = "0", taxes = new[] { $"s_iva_{r.VatPercent}" } }),
        payments_detail = sale.Payments.Select(ShowPayment),
    };

    private static object ShowPayment(BillPayment p) =>
        new { id = p.Id, amount = Money(p.Amount), date = LocalDatePattern.Iso.Format(p.Date), bank_id = p.TreasuryId };

    private static readonly InstantPattern Second = InstantPattern.CreateWithInvariantCulture("uuuu-MM-dd'T'HH:mm:ss'+00:00'");

    private static readonly IReadOnlyList<Treasury> Accounts =
    [
        Bank, Savings, Cards, StoreTill,
        new("5f3a1c9e7b2d4a6800c1d2e7", 44100001, "Stripe - Entradas", IsGateway: true),
        new("5f3a1c9e7b2d4a6800c1d2e8", 44100002, "Stripe - Autobuses", IsGateway: true),
        new("5f3a1c9e7b2d4a6800c1d2e9", 44100004, "Stripe - Hielo", IsGateway: true),
    ];

    private static Treasury TreasuryOf(JsonNode? node, string field) =>
        Accounts.Single(t => string.Equals(t.Id, Text(node, field), StringComparison.Ordinal));

    private static HttpResponseMessage Page(VendorCall call, IEnumerable<object> all)
    {
        var skip = int.Parse(call["cursor"] ?? "0", CultureInfo.InvariantCulture);
        var limit = int.Parse(call["limit"] ?? "50", CultureInfo.InvariantCulture);
        var items = all.Skip(skip).Take(limit + 1).ToList();
        return Ok(new
        {
            items = items.Take(limit),
            has_more = items.Count > limit,
            cursor = items.Count > limit ? (skip + limit).ToString(CultureInfo.InvariantCulture) : null,
        });
    }

    private static (LocalDate From, LocalDate Until) Period(VendorCall call) =>
        (LocalDatePattern.Iso.Parse(call["start_date"]!).Value, LocalDatePattern.Iso.Parse(call["end_date"]!).Value);

    private static string Money(decimal amount) => amount.ToString("F2", CultureInfo.InvariantCulture);

    private static string Plain(decimal number) => number.ToString("0.##", CultureInfo.InvariantCulture);

    private static string? Optional(JsonNode? node, string field) => node![field]?.GetValue<string>();

    private static string Text(JsonNode? node, string field) => Optional(node, field)
        ?? throw new NotSupportedException($"The demo's Holded was sent nothing for {field}.");

    private static int Number(JsonNode? node, string field) => node![field]!.GetValue<int>();

    private static decimal Amount(JsonNode? node, string field) => decimal.Parse(Text(node, field), CultureInfo.InvariantCulture);

    private static LocalDate Day(JsonNode? node, string field) => LocalDatePattern.Iso.Parse(Text(node, field)).Value;
}
