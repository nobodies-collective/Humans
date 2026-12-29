using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Humans.Stripe.Services;
using Humans.Tickets.Contracts;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Hosting;
using NodaTime;
using static Humans.DemoData.Host.StripeBooks;

namespace Humans.DemoData.Host;

/// <summary>
/// Stands in for Stripe, which takes the card payments. The tickets account is <see cref="PretendTicketShop"/> seen from
/// Stripe's side, so both tell the same story; the story sells on the others.
/// </summary>
internal sealed class PretendStripe(IHostEnvironment files, IClock clock, PretendTicketShop tickets) : PretendVendor<StripeBooks>("stripe", files)
{
    public const string Tickets = "acct_1Pb7KdHq2vTickets";
    public const string Buses = "acct_1Pb7Lm94rwBuses";
    public const string Store = "acct_1Pb7Mx0sZcStore";
    public const string Ice = "acct_1Qe3Vt61nYIce";

    /// <summary>The Store's Pay button has a key of its own, which only opens checkouts.</summary>
    public const string CheckoutKey = "rk_demo_checkout";

    /// <summary>What Stripe signs its messages to the app with.</summary>
    public const string MessageSecret = "whsec_demo";

    private const string SharedKey = "rk_demo_shared";
    private const string IceKey = "rk_demo_ice";

    private const string OrderField = "humans_store_order_id";

    private static readonly Duration Week = Duration.FromDays(7);
    private static readonly Duration Year = Duration.FromDays(365);

    /// <summary>The names the real accounts have. The ice stand has a key of its own; one key reads the other three.</summary>
    public static readonly IReadOnlyList<StripeMirrorAccount> Accounts =
    [
        new() { Name = "Tickets", Id = Tickets, ApiKey = SharedKey },
        new() { Name = "Buses", Id = Buses, ApiKey = SharedKey },
        new() { Name = "Store", Id = Store, ApiKey = SharedKey },
        new() { Name = "ICE", Id = Ice, KeyVariable = "STRIPE_ICE_READ_KEY", ApiKey = IceKey },
    ];

    /// <summary>Everything on one account so far, as the bookkeeper downloads it.</summary>
    public async Task<(IReadOnlyList<Movement> Movements, IReadOnlyList<Payout> Payouts)> StatementAsync(string account) =>
        account is Tickets ? await TicketsAsync() : await ReadAsync(books => OwnBooks(books, account));

    /// <summary>A message to the app about <paramref name="page"/>, and its signature.</summary>
    public static (string Body, string Signature) Tell(PayPage page, string what)
    {
        var body = JsonSerializer.Serialize(new { id = $"evt_{page.Id}_{what}", @object = "event", type = what, data = new { @object = Show(page) } });
        // The app's library holds the signature against the computer's clock, not the story's.
        var second = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var signed = HMACSHA256.HashData(Encoding.UTF8.GetBytes(MessageSecret), Encoding.UTF8.GetBytes($"{second}.{body}"));
        return (body, $"t={second},v1={Convert.ToHexStringLower(signed)}");
    }

    protected override async Task<HttpResponseMessage?> AnswerAsync(StripeBooks books, VendorCall call)
    {
        var key = call.Request.Headers.Authorization?.Parameter;
        if (key is CheckoutKey)
            return await CheckOutAsync(books, call);
        var account = key is IceKey ? Ice : call.Request.Headers.GetValues("Stripe-Context").Single();
        if (account is Ice && books.IsIceKeyExpired)
            return Refused(HttpStatusCode.Unauthorized, "Expired API key provided: rk_live_****************ICE1", "api_key_expired");
        if (call.Method is not "GET")
            return null;

        var (movements, payouts) = account is Tickets ? await TicketsAsync() : OwnBooks(books, account);
        var now = clock.GetCurrentInstant();
        return call.Path switch
        {
            [_, "balance_transactions"] when call["payout"] is { } payout =>
                Page(call, [.. movements.Where(m => string.Equals(m.PayoutId, payout, StringComparison.Ordinal))], m => m.Id, m => Show(m, now, isExpanded: false)),
            [_, "balance_transactions"] => Page(call, movements, m => m.Id, m => Show(m, now, isExpanded: true)),
            [_, "payouts"] => Page(call, payouts, p => p.Id, p => Show(p, movements, now)),
            [_, "balance"] when account is Ice && books.IsIceWithoutEuros => Ok(new
            {
                @object = "balance",
                available = Array.Empty<object>(),
                pending = Array.Empty<object>(),
                livemode = false,
            }),
            [_, "balance"] => Ok(new
            {
                @object = "balance",
                available = Totals(movements.Where(m => m.AvailableOn <= now)),
                // Money it holds back is in neither until it lets go of it.
                pending = Totals(movements.Where(m => m.AvailableOn > now && m.Type is not "reserve_transaction")),
                livemode = false,
            }),
            [_, "refunds"] => Page(call, [.. movements.Where(m => m.Type is "refund" && string.Equals(m.Intent, call["payment_intent"], StringComparison.Ordinal))],
                m => m.Source!, ShowRefund),
            [_, "payment_intents", var intent] => Ok(new
            {
                id = intent,
                @object = "payment_intent",
                latest_charge = movements.Where(m => m.Type is "charge" && string.Equals(m.Intent, intent, StringComparison.Ordinal))
                    .Select(m => new { id = m.Source, @object = "charge", amount = m.Amount, currency = m.Currency, created = m.At.ToUnixTimeSeconds() }).Single(),
            }),
            _ => null,
        };
    }

    private async Task<HttpResponseMessage?> CheckOutAsync(StripeBooks books, VendorCall call)
    {
        switch (call.Method, call.Path[1..])
        {
            case ("GET", ["checkout", "sessions"]):
                return Page(call, books.PayPages, c => c.Id, Show);
            case ("POST", ["checkout", "sessions"]):
                var form = QueryHelpers.ParseQuery(await call.Request.Content!.ReadAsStringAsync());
                return Ok(Show(books.Open(call.Request.Headers.GetValues("Idempotency-Key").Single(), clock.GetCurrentInstant(),
                    long.Parse(form["line_items[0][price_data][unit_amount]"].ToString(), CultureInfo.InvariantCulture),
                    form["line_items[0][price_data][product_data][name]"].ToString(), Guid.Parse(form[$"metadata[{OrderField}]"].ToString()),
                    form["success_url"].ToString(), form.TryGetValue("customer_email", out var email) ? email.ToString() : null)));
        }

        if (call.Path is not [_, "checkout", "sessions", var id, .. var rest] || books.PayPages.Find(c => string.Equals(c.Id, id, StringComparison.Ordinal)) is not { } page)
            return null;
        switch (call.Method, rest)
        {
            case ("GET", []):
                return Ok(Show(page));
            case ("POST", ["expire"]) when page.Status is not "open":
                return Refused(HttpStatusCode.BadRequest, "Only Checkout Sessions with a status in [\"open\"] can be expired.", "resource_missing");
            case ("POST", ["expire"]):
                page.Status = "expired";
                return Ok(Show(page));
            default:
                return null;
        }
    }

    /// <summary>The story writes some of it a few days late.</summary>
    private static (IReadOnlyList<Movement>, IReadOnlyList<Payout>) OwnBooks(StripeBooks books, string account) => (
        [.. books.Movements.Where(m => string.Equals(m.Account, account, StringComparison.Ordinal)).OrderBy(m => m.At)],
        [.. books.Payouts.Where(p => string.Equals(p.Account, account, StringComparison.Ordinal))]);

    /// <summary>The shop lists at most a year at a time.</summary>
    private async Task<(IReadOnlyList<Movement>, IReadOnlyList<Payout>)> TicketsAsync()
    {
        var entries = new List<PaymentLedgerEntry>();
        var payouts = new List<PaymentPayout>();
        var until = clock.GetCurrentInstant() + Duration.FromDays(1);
        for (var years = 0; years < 3; years++, until -= Year)
        {
            var ledger = await tickets.GetPaymentLedgerAsync(until - Year, until)
                ?? throw new InvalidOperationException("The demo ticket shop shows no payments.");
            entries.AddRange(ledger.Entries);
            payouts.AddRange(ledger.Payouts);
        }

        string? PaidOutBy(PaymentLedgerEntry entry) => entry.Kind is PaymentLedgerEntryKind.Payout ? null : payouts
            .Where(p => p.ContentsNetMinor is not null && entry.CreatedAt < p.CreatedAt && entry.CreatedAt >= p.CreatedAt - Week)
            // The shop's own list of this payout leaves its bill out.
            .Where(p => entry.Kind is not PaymentLedgerEntryKind.Fee || p.ContentsNetMinor == p.AmountMinor)
            .Select(p => PayoutId(p)).FirstOrDefault();
        return (
            [.. entries.OrderBy(e => e.CreatedAt).Select(e => FromShop(e, payouts, PaidOutBy(e)))],
            [.. payouts.OrderBy(p => p.CreatedAt).Select(p => new Payout(PayoutId(p), Tickets, p.CreatedAt, p.ArrivalAt ?? p.CreatedAt, p.AmountMinor, p.ContentsNetMinor is not null)
            {
                Failure = p.Status is "failed" ? "The bank account has been closed." : null,
            })]);
    }

    private static Movement FromShop(PaymentLedgerEntry entry, IReadOnlyList<PaymentPayout> payouts, string? payout)
    {
        var id = entry.Id.Replace("demo-", "", StringComparison.Ordinal);
        var (type, category, source) = entry.Kind switch
        {
            PaymentLedgerEntryKind.Charge when entry.AmountMinor < 0 => ("payment_failure_refund", "charge_failure", "pyr"),
            PaymentLedgerEntryKind.Charge => ("charge", "charge", "ch"),
            PaymentLedgerEntryKind.Refund => ("refund", "refund", "re"),
            PaymentLedgerEntryKind.Chargeback => ("adjustment", "dispute", "du"),
            PaymentLedgerEntryKind.Fee => ("stripe_fee", "fee", null),
            PaymentLedgerEntryKind.Payout when entry.AmountMinor > 0 => ("payout_failure", "payout_reversal", null),
            PaymentLedgerEntryKind.Payout => ("payout", "payout", null),
            _ => throw new NotSupportedException($"The demo's Stripe doesn't know the ticket shop's {entry.Kind}."),
        };
        return new Movement($"txn_{id}", Tickets, type, category, entry.CreatedAt, entry.AmountMinor, entry.FeeMinor)
        {
            AvailableOn = entry.CreatedAt,
            Source = type is "payout" ? PayoutId(payouts.Single(p => p.CreatedAt == entry.CreatedAt)) : source is null ? null : $"{source}_{id}",
            Intent = entry.HumansOrderId is { } order ? $"pi_{order:N}" : null,
            Text = entry.Description ?? "Ticket order",
            Order = entry.HumansOrderId,
            PayoutId = payout,
        };
    }

    private static string PayoutId(PaymentPayout payout) => TicketPayout(int.Parse(payout.Id[(payout.Id.LastIndexOf('-') + 1)..], CultureInfo.InvariantCulture));

    /// <summary>What Stripe calls the shop's payout of that week.</summary>
    public static string TicketPayout(int week) => $"po_{VendorIds.Of("ticket payout", week)}";

    private static object Show(Movement m, Instant now, bool isExpanded) => new
    {
        id = m.Id,
        @object = "balance_transaction",
        amount = m.Amount,
        fee = m.Fee,
        net = m.Net,
        currency = m.Currency,
        created = m.At.ToUnixTimeSeconds(),
        available_on = m.AvailableOn.ToUnixTimeSeconds(),
        status = m.AvailableOn <= now ? "available" : "pending",
        type = m.Type,
        reporting_category = m.Category,
        description = m.Text,
        source = m.Source is null || !isExpanded ? (object?)m.Source : new
        {
            id = m.Source,
            @object = m.Source.Split('_')[0] switch { "ch" => "charge", "re" or "pyr" => "refund", "du" => "dispute", "po" => "payout", var other => throw new NotSupportedException(other) },
            payment_intent = m.Intent,
            status = m.Type is "refund" ? RefundStatus(m) : null,
            billing_details = new { name = m.Name, email = m.Email },
            metadata = m.Order is { } order ? new Dictionary<string, string>(StringComparer.Ordinal) { ["humans_order_id"] = order.ToString() } : [],
        },
    };

    private static object ShowRefund(Movement m) => new
    {
        id = m.Source,
        @object = "refund",
        amount = -m.Amount,
        currency = m.Currency,
        created = m.At.ToUnixTimeSeconds(),
        payment_intent = m.Intent,
        status = RefundStatus(m),
    };

    private static string RefundStatus(Movement m) => m.IsOnItsWay ? "pending" : "succeeded";

    /// <summary>There is no payment page: the Pay button brings you straight back to the order.</summary>
    private static object Show(PayPage c) => new
    {
        id = c.Id,
        @object = "checkout.session",
        amount_total = c.Amount,
        currency = "eur",
        created = c.At.ToUnixTimeSeconds(),
        customer_email = c.Email,
        metadata = new Dictionary<string, string>(StringComparer.Ordinal) { [OrderField] = c.Order.ToString() },
        payment_intent = c.Intent,
        payment_status = c.IsPaid ? "paid" : "unpaid",
        status = c.Status,
        url = c.Status is "open" ? c.BackTo : null,
    };

    private static object Show(Payout p, IReadOnlyList<Movement> movements, Instant now) => new
    {
        id = p.Id,
        @object = "payout",
        amount = p.Amount,
        currency = "eur",
        created = p.At.ToUnixTimeSeconds(),
        arrival_date = p.ArrivesOn.ToUnixTimeSeconds(),
        automatic = p.IsAutomatic,
        reconciliation_status = p.IsAutomatic ? "completed" : "not_applicable",
        method = p.IsInstant ? "instant" : "standard",
        status = p.Failure is not null ? "failed" : p.ArrivesOn > now ? "in_transit" : "paid",
        failure_code = p.Failure is null ? null : "account_closed",
        failure_message = p.Failure,
        statement_descriptor = "ELSEWHERE",
        balance_transaction = movements.First(m => string.Equals(m.Source, p.Id, StringComparison.Ordinal)).Id,
    };

    private static IEnumerable<object> Totals(IEnumerable<Movement> movements) =>
        movements.GroupBy(m => m.Currency, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new { amount = g.Sum(m => m.Net), currency = g.Key });

    /// <summary>Newest first, as Stripe lists.</summary>
    private static HttpResponseMessage Page<T>(VendorCall call, IReadOnlyList<T> all, Func<T, string> id, Func<T, object> show)
    {
        var limit = int.Parse(call["limit"] ?? "10", CultureInfo.InvariantCulture);
        var items = all.Reverse();
        if (call["starting_after"] is { } last)
            items = items.SkipWhile(i => !string.Equals(id(i), last, StringComparison.Ordinal)).Skip(1);
        var page = items.Take(limit + 1).ToList();
        return Ok(new { @object = "list", data = page.Take(limit).Select(show), has_more = page.Count > limit, url = call.Request.RequestUri!.AbsolutePath });
    }

    private static HttpResponseMessage Refused(HttpStatusCode status, string message, string code)
    {
        var answer = Ok(new { error = new { message, type = "invalid_request_error", code } });
        answer.StatusCode = status;
        return answer;
    }
}
