using System.Globalization;
using System.Net;
using Humans.Stripe.Services;
using Humans.Tickets.Contracts;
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

    private const string SharedKey = "rk_demo_shared";
    private const string IceKey = "rk_demo_ice";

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

    /// <summary>The ice stand's key ran out, until the story clears it.</summary>
    public bool IsIceKeyExpired { get; set; }

    /// <summary>Everything on one account so far, as the bookkeeper downloads it.</summary>
    public async Task<(IReadOnlyList<Movement> Movements, IReadOnlyList<Payout> Payouts)> StatementAsync(string account) =>
        account is Tickets ? await TicketsAsync() : await ReadAsync(books => OwnBooks(books, account));

    protected override async Task<HttpResponseMessage?> AnswerAsync(StripeBooks books, VendorCall call)
    {
        var key = call.Request.Headers.Authorization?.Parameter;
        var account = key is IceKey ? Ice : call.Request.Headers.GetValues("Stripe-Context").Single();
        if (account is Ice && IsIceKeyExpired)
            return Refused(HttpStatusCode.Unauthorized, "Expired API key provided: rk_live_****************ICE1");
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
            [_, "balance"] => Ok(new
            {
                @object = "balance",
                available = Totals(movements.Where(m => m.AvailableOn <= now)),
                // Money it holds back is in neither until it lets go of it.
                pending = Totals(movements.Where(m => m.AvailableOn > now && m.Type is not "reserve_transaction")),
                livemode = false,
            }),
            _ => null,
        };
    }

    private static (IReadOnlyList<Movement>, IReadOnlyList<Payout>) OwnBooks(StripeBooks books, string account) => (
        [.. books.Movements.Where(m => string.Equals(m.Account, account, StringComparison.Ordinal))],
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
            billing_details = new { name = m.Name, email = m.Email },
            metadata = m.Order is { } order ? new Dictionary<string, string>(StringComparer.Ordinal) { ["humans_order_id"] = order.ToString() } : [],
        },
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

    private static HttpResponseMessage Refused(HttpStatusCode status, string message)
    {
        var answer = Ok(new { error = new { message, type = "invalid_request_error", code = "api_key_expired" } });
        answer.StatusCode = status;
        return answer;
    }
}
