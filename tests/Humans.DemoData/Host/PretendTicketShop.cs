using System.Text.Json;
using Humans.Tickets.Contracts;
using Microsoft.Extensions.Hosting;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;

namespace Humans.DemoData.Host;

/// <summary>
/// What becomes of a payment in <see cref="PretendTicketShop"/>. The last group is paid by card and wrong in the shop's
/// own books, so the ticket team's reconciliation has one of every difference.
/// </summary>
internal enum Payment
{
    /// <summary>Paid by card as soon as the buyer comes back, which is what anybody trying the buy page gets.</summary>
    Card,

    /// <summary>The buyer never pays.</summary>
    None,

    /// <summary>A bank transfer that is still on its way.</summary>
    TransferOnItsWay,

    /// <summary>A bank transfer: a person has to refund it by hand.</summary>
    Transfer,

    /// <summary>A bank debit: a refund takes days.</summary>
    Debit,

    /// <summary>A bank debit that came back unpaid.</summary>
    DebitReturned,

    /// <summary>The buyer's bank took the money back.</summary>
    Disputed,

    /// <summary>The card takes no refund.</summary>
    RefundDeclined,

    /// <summary>Listed under another number than the app was told.</summary>
    RecordedElsewhere,
    BilledTwice,
    TotalOff,
    RefundedThere,
    DisputedThere,
    TicketCountOff,
    FeeOff,

    /// <summary>The order lapsed, and the money came in afterwards.</summary>
    PaidTooLate,
}

/// <summary>
/// Stands in for the company that takes the money for tickets. It keeps its own books in the demo's folder, as a real
/// one would, so a demo that is opened again tomorrow still agrees with the app.
/// </summary>
internal sealed class PretendTicketShop : ITicketingPlatform
{
    public const string ShopKey = "demo";

    private const long ChargebackFee = 2000;
    private const long WeeklyBill = 250;

    private static readonly Duration Week = Duration.FromDays(7);

    /// <summary>It refuses to list more, which is how the page for a shop that can't be read is shown.</summary>
    private static readonly Duration LongestPeriod = Duration.FromDays(370);

    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions().ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);

    private readonly IClock _clock;
    private readonly string _file;
    private readonly SemaphoreSlim _books = new(1, 1);
    private readonly Dictionary<string, Order> _orders;

    public PretendTicketShop(IHostEnvironment files, IClock clock)
    {
        _clock = clock;
        _file = Path.Combine(files.ContentRootPath, "ticket-shop.json");
        _orders = File.Exists(_file)
            ? JsonSerializer.Deserialize<List<Order>>(File.ReadAllText(_file), Json)!.ToDictionary(o => o.Id, StringComparer.Ordinal)
            : new Dictionary<string, Order>(StringComparer.Ordinal);
    }

    /// <summary>How the next order is going to be paid.</summary>
    public Payment Next { get; set; }

    public string Key => ShopKey;

    public bool IsConfigured => true;

    public PlatformSetup Setup { get; } = new(
        "Demo ticket shop", "Part of the demo", AdminUrl: null, Settings: [], WebhookPath: null,
        [
            "Takes no money: an order counts as paid as soon as the buyer comes back.",
            "Some of its orders are wrong on purpose, so the reconciliation has something to find.",
        ]);

    public Task<PlatformOrderSession> CreateOrderAsync(PlatformOrderRequest request, CancellationToken ct = default) => InBooksAsync(() =>
    {
        var order = new Order(
            $"demo-{request.OrderId:N}", request.OrderId, _clock.GetCurrentInstant(), request.ExpiresAt,
            request.Lines.Sum(l => l.AmountMinor), request.Lines.Count(l => l.Kind == OrderLineKind.Ticket), Next);
        _orders.TryAdd(order.Id, order);
        Next = Payment.Card;
        // There is no page to pay on, so the buyer is sent straight back.
        return new PlatformOrderSession(order.Id, new Uri(request.ReturnUrl.PathAndQuery, UriKind.Relative));
    });

    public Task<PlatformOrderStatus> GetStatusAsync(string platformOrderId, CancellationToken ct = default) => InBooksAsync(() =>
    {
        var order = Find(platformOrderId);
        order.PaidAt ??= order.IsPaidAtOnce ? _clock.GetCurrentInstant() : null;
        return StatusOf(order);
    });

    public Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default) => InBooksAsync(() =>
    {
        var order = Find(request.PlatformOrderId);
        var id = $"demo-refund-{request.RefundId:N}";
        var result = order.How switch
        {
            // .invalid never resolves, so the link goes nowhere.
            Payment.Transfer => new RefundResult(RefundState.ManualRequired, null, null, new Uri("https://ticket-shop.invalid/refunds")),
            Payment.Debit => new RefundResult(RefundState.Pending, id, null),
            Payment.RefundDeclined => new RefundResult(RefundState.Failed, id, "The card was closed."),
            _ => new RefundResult(RefundState.Succeeded, id, null),
        };
        // Asking twice for the same refund answers the same and pays once.
        if (result.State is RefundState.Succeeded && order.Refunds.All(r => !string.Equals(r.Id, id, StringComparison.Ordinal)))
            order.Refunds.Add(new Refund(id, _clock.GetCurrentInstant(), request.AmountMinor));
        return result;
    });

    public Task CancelAsync(string platformOrderId, CancellationToken ct = default) => InBooksAsync(() =>
    {
        var order = Find(platformOrderId);
        if (order.IsPaidAtOnce || order.How is Payment.TransferOnItsWay)
            throw new TicketingPlatformException($"Order {platformOrderId} is already paid.");
        order.ClosedAt ??= _clock.GetCurrentInstant();
        return true;
    });

    /// <summary>The shop never wrote down a name or an address.</summary>
    public Task ErasePersonalDataAsync(string platformOrderId, string email, CancellationToken ct = default) => Task.CompletedTask;

    public Task EraseEventPersonalDataAsync(string? platformEventRef, CancellationToken ct = default) => Task.CompletedTask;

    public Task<IReadOnlyList<PlatformFinding>> CheckAsync(string? platformEventRef, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PlatformFinding>>(platformEventRef is null
            ? [new PlatformFinding(true, "The shop answers.")]
            :
            [
                new PlatformFinding(true, "The shop answers."),
                new PlatformFinding(false, $"It has no event {platformEventRef}: this shop keeps no events, so leave the platform's event empty."),
            ]);

    public string? EventRefOf(string platformOrderId) => null;

    public Task<IReadOnlyList<PlatformOrderSummary>> ListOrdersAsync(
        string? platformEventRef, Instant from, Instant to, CancellationToken ct = default) => InBooksAsync<IReadOnlyList<PlatformOrderSummary>>(() =>
    {
        RequireShort(from, to);
        var listed = new List<PlatformOrderSummary>();
        foreach (var order in InOrder())
        {
            var status = StatusOf(order);
            var row = new PlatformOrderSummary(order.Id, order.HumansOrderId, order.At, status.State,
                order.Total, order.Tickets, status.RefundedMinor, status.ChargedBackMinor);
            listed.Add(order.How switch
            {
                Payment.RecordedElsewhere => row with { PlatformOrderId = $"{order.Id}-b" },
                Payment.TotalOff => row with { TotalMinor = WrongTotal(order) },
                Payment.RefundedThere => row with { RefundedMinor = order.Total },
                Payment.DisputedThere => row with { ChargedBackMinor = order.Total },
                Payment.TicketCountOff => row with { TicketCount = order.Tickets + 1 },
                Payment.PaidTooLate when order.ClosedAt is not null => row with { State = PlatformOrderState.Paid },
                _ => row,
            });
            if (order.How is Payment.BilledTwice)
                listed.Add(row with { PlatformOrderId = $"{order.Id}-b", CreatedAt = order.At + Duration.FromMinutes(1) });
        }

        if (UnknownToTheApp() is { } sale)
        {
            var row = new PlatformOrderSummary("demo-made-in-the-shop", null, sale.At, PlatformOrderState.Paid, sale.Total, 1, 0, 0);
            listed.Add(row);
            listed.Add(row with { PlatformOrderId = "demo-test-copy", HumansOrderId = sale.OtherOrder });
        }

        return [.. listed.Where(o => o.CreatedAt >= from && o.CreatedAt < to)];
    });

    /// <summary>
    /// Every payment and refund, and a payout for each full week since the first sale. The second payout doesn't add up,
    /// the third failed and the fourth was made by hand.
    /// </summary>
    public Task<PaymentLedger?> GetPaymentLedgerAsync(Instant from, Instant to, CancellationToken ct = default) => InBooksAsync<PaymentLedger?>(() =>
    {
        RequireShort(from, to);
        var entries = InOrder().SelectMany(Movements).ToList();
        var payouts = new List<PaymentPayout>();
        if (UnknownToTheApp() is { } sale)
        {
            entries.Add(Entry("made-in-the-shop", sale.At, PaymentLedgerEntryKind.Charge, sale.Total, CardFee(sale.Total), null, "Sold in the shop itself"));
            entries.Add(Entry("test-copy", sale.At, PaymentLedgerEntryKind.Charge, sale.Total, CardFee(sale.Total), sale.OtherOrder, null));

            var start = InOrder().First().At;
            for (var week = 1; start + Week <= _clock.GetCurrentInstant(); start += Week, week++)
                PayOut(week, start, start + Week, entries, payouts);
        }

        bool Asked(Instant at) => at >= from && at < to;
        return new PaymentLedger([.. entries.Where(e => Asked(e.CreatedAt))], [.. payouts.Where(p => Asked(p.CreatedAt))]);
    });

    private static void PayOut(int week, Instant start, Instant end, List<PaymentLedgerEntry> entries, List<PaymentPayout> payouts)
    {
        entries.Add(Entry($"bill-{week}", end - Duration.FromHours(1), PaymentLedgerEntryKind.Fee, -WeeklyBill, 0, null, "Weekly bill"));
        var contents = entries.Where(e => e.CreatedAt >= start && e.CreatedAt < end && e.Kind is not PaymentLedgerEntryKind.Payout).ToList();
        var net = contents.Sum(e => e.AmountMinor - e.FeeMinor);
        if (net <= 0)
            return;

        entries.Add(Entry($"payout-{week}", end, PaymentLedgerEntryKind.Payout, -net, 0, null, "Payout to the bank"));
        if (week == 3)
            entries.Add(Entry($"payout-{week}-back", end + Duration.FromDays(1), PaymentLedgerEntryKind.Payout, net, 0, null, "Payout sent back by the bank"));
        payouts.Add(new PaymentPayout($"demo-payout-{week}", end, end + Duration.FromDays(2), net, week == 3 ? "failed" : "paid",
            week switch { 2 => net - WeeklyBill, 4 => null, _ => net }, contents.Count));
    }

    private static IEnumerable<PaymentLedgerEntry> Movements(Order order)
    {
        var id = order.HumansOrderId.ToString("N");
        if (order.How is Payment.DebitReturned)
        {
            yield return Entry(id, order.At, PaymentLedgerEntryKind.Charge, order.Total, 0, order.HumansOrderId, "Bank debit");
            yield return Entry($"{id}-back", order.At + Duration.FromDays(3), PaymentLedgerEntryKind.Charge, -order.Total, 0, order.HumansOrderId, "Bank debit returned unpaid");
            yield break;
        }

        var paidAt = order.PaidAt ?? (order.How is Payment.PaidTooLate ? order.ClosedAt + Duration.FromHours(1) : null);
        if (paidAt is not { } at)
            yield break;

        var fee = FeeOf(order) + (order.How is Payment.FeeOff ? 30 : 0);
        yield return Entry(id, at, PaymentLedgerEntryKind.Charge, order.How is Payment.TotalOff ? WrongTotal(order) : order.Total, fee, order.HumansOrderId, null);
        foreach (var refund in order.Refunds)
            yield return Entry(refund.Id, refund.At, PaymentLedgerEntryKind.Refund, -refund.Amount, 0, order.HumansOrderId, null);
        if (order.How is Payment.RefundedThere)
            yield return Entry($"{id}-refund", at + Duration.FromDays(1), PaymentLedgerEntryKind.Refund, -order.Total, 0, order.HumansOrderId, "Refunded in the shop itself");
        if (order.How is Payment.Disputed or Payment.DisputedThere)
            yield return Entry($"{id}-dispute", at + Duration.FromDays(2), PaymentLedgerEntryKind.Chargeback, -order.Total, ChargebackFee, order.HumansOrderId, "Chargeback");
    }

    private static PlatformOrderStatus StatusOf(Order order)
    {
        if (order.PaidAt is { } paidAt)
        {
            return new PlatformOrderStatus(PlatformOrderState.Paid, FeeOf(order), MethodOf(order.How), paidAt,
                RefundedMinor: order.Refunds.Sum(r => r.Amount), ChargedBackMinor: order.How is Payment.Disputed ? order.Total : 0);
        }

        var state = order.How switch
        {
            Payment.TransferOnItsWay => PlatformOrderState.Processing,
            Payment.DebitReturned => PlatformOrderState.Failed,
            _ when order.ClosedAt is { } closed => closed >= order.ExpiresAt ? PlatformOrderState.Expired : PlatformOrderState.Cancelled,
            _ => PlatformOrderState.Pending,
        };
        return new PlatformOrderStatus(state, null, state is PlatformOrderState.Processing or PlatformOrderState.Failed ? MethodOf(order.How) : null, null);
    }

    /// <summary>
    /// Two sales the app never heard of, on the day of the first one: one made in the shop itself, and one by a test copy
    /// of the app that shares the account, which has an order number of its own.
    /// </summary>
    private (Instant At, long Total, Guid OtherOrder)? UnknownToTheApp() => InOrder().FirstOrDefault() is { } first
        ? (first.At + Duration.FromHours(5), first.Total, new Guid([.. first.HumansOrderId.ToByteArray().Reverse()]))
        : null;

    private IEnumerable<Order> InOrder() => _orders.Values.OrderBy(o => o.At);

    private Order Find(string id) => _orders.TryGetValue(id, out var order)
        ? order
        : throw new TicketingPlatformException($"The demo ticket shop never sold {id}.");

    /// <summary>Stripe's names for the ways to pay, as the real platforms report them.</summary>
    private static string MethodOf(Payment payment) => payment switch
    {
        Payment.Transfer or Payment.TransferOnItsWay => "customer_balance",
        Payment.Debit or Payment.DebitReturned => "sepa_debit",
        _ => "card",
    };

    private static long FeeOf(Order order) => order.How switch
    {
        Payment.Transfer => 0,
        Payment.Debit => 35,
        _ => CardFee(order.Total),
    };

    private static long CardFee(long total) => total * 15 / 1000 + 25;

    private static long WrongTotal(Order order) => order.Total + 500;

    private static void RequireShort(Instant from, Instant to)
    {
        if (to - from > LongestPeriod)
            throw new TicketingPlatformException("the demo ticket shop lists at most a year at a time.");
    }

    private static PaymentLedgerEntry Entry(string id, Instant at, PaymentLedgerEntryKind kind, long amount, long fee, Guid? order, string? text) =>
        new($"demo-{id}", at, kind, amount, fee, order, text);

    /// <summary>One at a time, and written down before the answer is given.</summary>
    private async Task<T> InBooksAsync<T>(Func<T> act)
    {
        await _books.WaitAsync();
        try
        {
            var answer = act();
            await File.WriteAllTextAsync(_file, JsonSerializer.Serialize(_orders.Values, Json));
            return answer;
        }
        finally
        {
            _books.Release();
        }
    }

    private sealed record Refund(string Id, Instant At, long Amount);

    private sealed record Order(string Id, Guid HumansOrderId, Instant At, Instant ExpiresAt, long Total, int Tickets, Payment How)
    {
        public Instant? PaidAt { get; set; }
        public Instant? ClosedAt { get; set; }
        public List<Refund> Refunds { get; init; } = [];

        public bool IsPaidAtOnce => How is not (Payment.None or Payment.TransferOnItsWay or Payment.DebitReturned or Payment.PaidTooLate);
    }
}
