using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using NodaTime;
using NodaTime.Text;

namespace Humans.Integration.Tests.Infrastructure;

/// <summary>
/// Holded v2 at its HTTP edge: contacts, purchases, payments, journal entries and the bank feed, with the ledger that
/// follows from them. A request it does not know fails the test instead of reaching the network.
/// </summary>
internal sealed class FakeHolded(IClock clock) : HttpMessageHandler
{
    public const string BankAccountId = "sabadell";
    public const int BankLedgerAccount = 57200001;

    private static readonly DateTimeZone Madrid = DateTimeZoneProviders.Tzdb["Europe/Madrid"];
    private static readonly LocalDatePattern LedgerDate = LocalDatePattern.CreateWithInvariantCulture("dd/MM/yyyy");

    private readonly Lock _gate = new();
    private readonly List<HoldedContact> _contacts = [];
    private readonly List<HoldedPurchase> _purchases = [];
    private readonly List<HoldedLedgerLine> _ledger = [];
    private readonly List<HoldedBankLine> _bankLines = [];
    private readonly Dictionary<int, string> _expenseAccounts = [];
    private int _ids;
    private int _entries;

    /// <summary>The day every Holded document of this moment carries.</summary>
    public static LocalDate Today(IClock clock) => clock.GetCurrentInstant().InZone(Madrid).Date;

    /// <summary>What goes wrong with a request such as <c>POST /api/v2/purchases/{id}/payments</c>; null lets it through.</summary>
    public Func<string, HoldedFault?>? Fault { get; set; }

    public IReadOnlyList<HoldedContact> Contacts
    {
        get { lock (_gate) return [.. _contacts]; }
    }

    public IReadOnlyList<HoldedPurchase> Purchases
    {
        get { lock (_gate) return [.. _purchases]; }
    }

    /// <summary>The journal entries posted outside any document.</summary>
    public IReadOnlyList<HoldedLedgerLine> Entries
    {
        get { lock (_gate) return [.. _ledger.Where(l => l.Type is "entry")]; }
    }

    /// <summary>What the association owes on a creditor account.</summary>
    public decimal OwedOn(int account)
    {
        lock (_gate) return _ledger.Where(l => l.Account == account).Sum(l => l.Credit - l.Debit);
    }

    /// <summary>The bank debits the account; Holded shows the line as pending.</summary>
    public HoldedBankLine BankPays(decimal amount, string? text = null)
    {
        var line = new HoldedBankLine(NextId("mov"), Today(clock), -amount, text);
        lock (_gate) _bankLines.Add(line);
        return line;
    }

    /// <summary>Money owed on an account that no purchase document explains, such as a loan.</summary>
    public void Owe(int account, decimal amount)
    {
        lock (_gate) Post(Today(clock), "loan", "Loan", (BankLedgerAccount, amount, 0m), (account, 0m, amount));
    }

    /// <summary>The treasurer pays part of a document in Holded itself, dated the day before.</summary>
    public void SettleByHand(HoldedPurchase purchase, decimal amount)
    {
        lock (_gate) AddPayment(purchase, amount, Today(clock).PlusDays(-1), BankAccountId);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        var query = QueryHelpers.ParseQuery(request.RequestUri.Query).ToDictionary(q => q.Key, q => q.Value.ToString(), StringComparer.Ordinal);
        var body = request.Content?.Headers.ContentType?.MediaType is "application/json"
            ? JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken)) as JsonObject
            : null;

        var fault = Fault?.Invoke($"{request.Method} {path}");
        if (fault == HoldedFault.ServerError)
            return Answer(HttpStatusCode.InternalServerError, new JsonObject { ["error"] = "Holded is down." });

        HttpStatusCode status;
        JsonObject answer;
        lock (_gate) (status, answer) = Handle(request.Method.Method, path, query, body);
        // Holded saved it and answered a 500 all the same, as it did in production on 2026-11-05.
        return fault == HoldedFault.ServerErrorAfterSaving
            ? Answer(HttpStatusCode.InternalServerError, new JsonObject { ["error"] = "Holded is down." })
            : Answer(status, answer);
    }

    private (HttpStatusCode, JsonObject) Handle(string method, string path, Dictionary<string, string> query, JsonObject? body)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return (method, parts) switch
        {
            ("GET", ["api", "v2", "contacts"]) => Ok(List(_contacts.Select(ToJson))),
            ("GET", ["api", "v2", "contacts", var id]) => Ok(ToJson(Contact(id))),
            ("POST", ["api", "v2", "contacts"]) => Created(CreateContact(body!).Id),
            ("GET", ["api", "v2", "purchases"]) => Ok(List(_purchases.Select(ToJson))),
            ("GET", ["api", "v2", "purchases", var id]) => Ok(ToJson(Purchase(id))),
            ("POST", ["api", "v2", "purchases"]) => Created(CreatePurchase(body!).Id),
            ("POST", ["api", "v2", "purchases", var id, "attachments"]) => Attach(Purchase(id)),
            ("POST", ["api", "v2", "purchases", var id, "approve"]) => Approve(Purchase(id)),
            ("POST", ["api", "v2", "purchases", var id, "payments"]) => Pay(Purchase(id), body!),
            ("GET", ["api", "v2", "ledger-entries"]) => Ok(List(_ledger
                .Where(l => l.Date >= Iso(query["start_date"]) && l.Date < Iso(query["end_date"]))
                .Where(l => !query.TryGetValue("account", out var account) || l.Account == int.Parse(account, CultureInfo.InvariantCulture))
                .Select(ToJson))),
            ("POST", ["api", "v2", "ledger-entries"]) => PostEntry(body!),
            ("GET", ["api", "v2", "accounting-accounts"]) => Ok(List(ChartJson())),
            ("GET", ["api", "v2", "expenses-accounts"]) => Ok(List(_expenseAccounts.Select(a => new JsonObject { ["id"] = AccountId(a.Key), ["account_num"] = a.Key }))),
            ("POST", ["api", "v2", "expenses-accounts"]) => CreateExpenseAccount(body!),
            ("GET", ["api", "v2", "treasury", "accounts", BankAccountId, "bank-movements"]) => Ok(List(_bankLines
                .Where(l => l.Date >= Iso(query["start_date"]) && l.Date < Iso(query["end_date"])).Select(ToJson))),
            ("POST", ["api", "v2", "treasury", "accounts", BankAccountId, "bank-movements", var id, "reconcile"]) => Reconcile(id, body!),
            _ => throw new InvalidOperationException($"FakeHolded has no answer for {method} {path}."),
        };
    }

    private HoldedContact Contact(string id) => _contacts.Single(c => string.Equals(c.Id, id, StringComparison.Ordinal));

    private HoldedPurchase Purchase(string id) => _purchases.Single(p => string.Equals(p.Id, id, StringComparison.Ordinal));

    /// <summary>A creditor contact gets the next free 410 account.</summary>
    private HoldedContact CreateContact(JsonObject body)
    {
        var contact = new HoldedContact(NextId("con"), Text(body, "name")!, Text(body, "iban"), 41000001 + _contacts.Count);
        _contacts.Add(contact);
        return contact;
    }

    private HoldedPurchase CreatePurchase(JsonObject body)
    {
        var lines = body["items"]!.AsArray();
        var purchase = new HoldedPurchase(
            NextId("doc"), Text(body, "contact_id")!, Text(body, "contact_name")!, Text(body, "description"), Text(body, "notes"),
            Iso(Text(body, "date")!), Text(lines[0], "account"),
            [.. lines.Select(l => l!["price"]!.GetValue<decimal>())]);
        _purchases.Add(purchase);
        return purchase;
    }

    private static (HttpStatusCode, JsonObject) Attach(HoldedPurchase purchase)
    {
        purchase.Attachments++;
        return Ok([]);
    }

    /// <summary>Only an approved document reaches the ledger.</summary>
    private (HttpStatusCode, JsonObject) Approve(HoldedPurchase purchase)
    {
        if (purchase.ApprovedAt is not null)
            return (HttpStatusCode.BadRequest, new JsonObject { ["error"] = "Document already approved" });
        purchase.ApprovedAt = clock.GetCurrentInstant();
        var expense = _expenseAccounts.Keys.FirstOrDefault(a => string.Equals(AccountId(a), purchase.AccountId, StringComparison.Ordinal), 62900000);
        Post(purchase.Date, "purchase", purchase.Description, (expense, purchase.Total, 0m), (Contact(purchase.ContactId).Account, 0m, purchase.Total));
        return Ok([]);
    }

    private (HttpStatusCode, JsonObject) Pay(HoldedPurchase purchase, JsonObject body)
    {
        var amount = Money(body["amount"]);
        if (amount > purchase.Pending)
            return (HttpStatusCode.BadRequest, new JsonObject { ["error"] = "Payment exceeds the pending amount" });
        AddPayment(purchase, amount, Iso(Text(body, "date")!), Text(body, "treasury_id"));
        return Ok([]);
    }

    private void AddPayment(HoldedPurchase purchase, decimal amount, LocalDate date, string? bankId)
    {
        purchase.Payments.Add(new HoldedPayment(NextId("pay"), amount, date, bankId));
        // Holded drops the description Humans sends with a document payment.
        Post(date, "payment", "Payment", (Contact(purchase.ContactId).Account, amount, 0m), (BankLedgerAccount, 0m, amount));
    }

    private (HttpStatusCode, JsonObject) PostEntry(JsonObject body)
    {
        Post(Iso(Text(body, "date")!), "entry", Text(body, "notes"),
            [.. body["lines"]!.AsArray().Select(l => (l!["account"]!.GetValue<int>(), Money(l["debit"]), Money(l["credit"])))]);
        return Created(NextId("ent"));
    }

    private (HttpStatusCode, JsonObject) CreateExpenseAccount(JsonObject body)
    {
        var number = body["account_num"]!.GetValue<int>();
        _expenseAccounts.Add(number, Text(body, "name")!);
        return Created(AccountId(number));
    }

    /// <summary>The line reads reconciled once the payments named add up to it, else partial.</summary>
    private (HttpStatusCode, JsonObject) Reconcile(string id, JsonObject body)
    {
        var line = _bankLines.Single(l => string.Equals(l.Id, id, StringComparison.Ordinal));
        var paid = body["documents"]!.AsArray()
            .Select(d => _purchases.SelectMany(p => p.Payments).Single(p => string.Equals(p.Id, Text(d, "document_id"), StringComparison.Ordinal)))
            .Sum(p => p.Amount);
        line.Status = paid == -line.Amount ? "reconciled" : "partial";
        line.Reconciles++;
        return Ok([]);
    }

    private void Post(LocalDate date, string type, string? description, params (int Account, decimal Debit, decimal Credit)[] lines)
    {
        var entry = ++_entries;
        for (var i = 0; i < lines.Length; i++)
            _ledger.Add(new HoldedLedgerLine(entry, i + 1, date, lines[i].Account, lines[i].Debit, lines[i].Credit, type, description));
    }

    private IEnumerable<JsonObject> ChartJson() =>
        _expenseAccounts.Concat(_contacts.Select(c => KeyValuePair.Create(c.Account, c.Name)))
            .Append(KeyValuePair.Create(BankLedgerAccount, "Sabadell"))
            .Select(a =>
            {
                var lines = _ledger.Where(l => l.Account == a.Key).ToList();
                return new JsonObject
                {
                    ["id"] = AccountId(a.Key),
                    ["number"] = a.Key,
                    ["name"] = a.Value,
                    ["debit"] = Money(lines.Sum(l => l.Debit)),
                    ["credit"] = Money(lines.Sum(l => l.Credit)),
                    ["balance"] = Money(lines.Sum(l => l.Debit - l.Credit)),
                };
            });

    private static JsonObject ToJson(HoldedContact c) => new()
    {
        ["id"] = c.Id,
        ["name"] = c.Name,
        ["type"] = "creditor",
        ["iban"] = c.Iban,
        ["supplier_record"] = new JsonObject { ["num"] = c.Account, ["name"] = c.Name },
        ["client_record"] = new JsonArray(),
    };

    private static JsonObject ToJson(HoldedPurchase p) => new()
    {
        ["id"] = p.Id,
        ["document_number"] = p.Id,
        ["contact_id"] = p.ContactId,
        ["contact_name"] = p.ContactName,
        ["description"] = p.Description,
        ["notes"] = p.Notes,
        ["date"] = LocalDatePattern.Iso.Format(p.Date),
        ["subtotal"] = Money(p.Total),
        ["tax"] = Money(0m),
        ["total"] = Money(p.Total),
        ["payments_pending"] = Money(p.Pending),
        ["draft"] = p.ApprovedAt is null,
        ["approved_at"] = p.ApprovedAt is { } at ? OffsetDateTimePattern.GeneralIso.Format(at.InZone(Madrid).ToOffsetDateTime()) : null,
        ["currency"] = "eur",
        ["tags"] = new JsonArray(),
        ["lines"] = new JsonArray(new JsonObject { ["account"] = p.AccountId, ["tags"] = new JsonArray() }),
        ["payments_detail"] = new JsonArray([.. p.Payments.Select(x => new JsonObject
        {
            ["id"] = x.Id,
            ["amount"] = Money(x.Amount),
            ["date"] = LocalDatePattern.Iso.Format(x.Date),
            ["bank_id"] = x.BankId,
        })]),
    };

    private static JsonObject ToJson(HoldedLedgerLine l) => new()
    {
        ["id"] = $"ent_{l.Entry}",
        ["entry_number"] = l.Entry,
        ["line"] = l.Line,
        ["date"] = LedgerDate.Format(l.Date),
        ["account"] = l.Account,
        ["debit"] = Money(l.Debit),
        ["credit"] = Money(l.Credit),
        ["type"] = l.Type,
        ["description"] = l.Description,
        ["checked"] = false,
    };

    private static JsonObject ToJson(HoldedBankLine l) => new()
    {
        ["id"] = l.Id,
        ["booking_date"] = $"{LocalDatePattern.Iso.Format(l.Date)}T00:00:00+00:00",
        ["amount"] = Money(l.Amount),
        ["description"] = l.Text,
        ["status"] = l.Status,
    };

    private static JsonObject List(IEnumerable<JsonObject> items) => new() { ["items"] = new JsonArray([.. items]), ["has_more"] = false };

    private string NextId(string prefix) => $"{prefix}_{Interlocked.Increment(ref _ids)}";

    private static string AccountId(int number) => $"acc_{number.ToString(CultureInfo.InvariantCulture)}";

    private static string? Text(JsonNode? node, string name) => node?[name]?.GetValue<string>();

    /// <summary>v2 sends and takes money as decimal strings.</summary>
    private static string Money(decimal amount) => amount.ToString("F2", CultureInfo.InvariantCulture);

    private static decimal Money(JsonNode? node) => decimal.Parse(node!.GetValue<string>(), CultureInfo.InvariantCulture);

    private static LocalDate Iso(string date) => LocalDatePattern.Iso.Parse(date).Value;

    private static (HttpStatusCode, JsonObject) Ok(JsonObject body) => (HttpStatusCode.OK, body);

    private static (HttpStatusCode, JsonObject) Created(string id) => Ok(new JsonObject { ["id"] = id });

    private static HttpResponseMessage Answer(HttpStatusCode status, JsonObject body) =>
        new(status) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
}

internal enum HoldedFault
{
    /// <summary>A 500; nothing happened.</summary>
    ServerError,

    /// <summary>A 500, and Holded saved it.</summary>
    ServerErrorAfterSaving,
}

internal sealed record HoldedContact(string Id, string Name, string? Iban, int Account);

internal sealed record HoldedPayment(string Id, decimal Amount, LocalDate Date, string? BankId);

internal sealed record HoldedLedgerLine(
    int Entry, int Line, LocalDate Date, int Account, decimal Debit, decimal Credit, string Type, string? Description);

internal sealed record HoldedPurchase(
    string Id, string ContactId, string ContactName, string? Description, string? Notes, LocalDate Date, string? AccountId,
    IReadOnlyList<decimal> Lines)
{
    public List<HoldedPayment> Payments { get; } = [];
    public Instant? ApprovedAt { get; set; }
    public int Attachments { get; set; }
    public decimal Total => Lines.Sum();
    public decimal Pending => Total - Payments.Sum(p => p.Amount);
}

internal sealed record HoldedBankLine(string Id, LocalDate Date, decimal Amount, string? Text)
{
    public string Status { get; set; } = "pending";
    public int Reconciles { get; set; }
}
