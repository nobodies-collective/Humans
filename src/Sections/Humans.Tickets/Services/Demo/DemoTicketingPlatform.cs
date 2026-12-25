using Humans.Tickets.Contracts;
using Humans.Tickets.Data;
using Humans.Tickets.Domain.Checkout;
using NodaTime;

namespace Humans.Tickets.Services.Demo;

/// <summary>
/// How the demo platform answers for an order, kept in its platform order id. The last group is paid by card and wrong
/// on the platform's own side, one reconciliation difference each.
/// </summary>
internal enum DemoPayment
{
    /// <summary>Paid by card as soon as the buyer comes back: what anyone trying the buy page on a demo host gets.</summary>
    Card,
    /// <summary>The buyer never pays.</summary>
    Unpaid,
    /// <summary>A bank transfer that has not arrived yet.</summary>
    TransferOnItsWay,
    /// <summary>A bank transfer: a person refunds it by hand.</summary>
    Transfer,
    /// <summary>A bank debit: a refund stays on its way.</summary>
    Debit,
    /// <summary>A bank debit that came back unpaid.</summary>
    DebitReturned,
    /// <summary>The buyer's bank took the money back.</summary>
    Disputed,
    /// <summary>The card takes no refund.</summary>
    RefundDeclined,

    /// <summary>The platform lists it under another id than the one Humans recorded.</summary>
    RecordedElsewhere,
    BilledTwice,
    TotalOff,
    RefundedThere,
    DisputedThere,
    TicketCountOff,
    FeeOff,
    /// <summary>Lapsed unpaid in Humans; the platform took the money afterwards.</summary>
    PaidTooLate,
}

/// <summary>
/// A ticketing platform that lives inside Humans and takes no money, for the demo story and for trying the buy page on a
/// demo host. It calls nothing outside. Its refunds are the ones Tickets saved, so it keeps no state of its own.
/// </summary>
internal sealed class DemoTicketingPlatform(ITicketCheckoutRepository repository, IClock clock) : ITicketingPlatform
{
    internal const string PlatformKey = "demo";

    /// <summary>Longer periods fail, which is the only way to see the reconciliation of a platform that cannot be read.</summary>
    internal static readonly Duration LongestPeriod = Duration.FromDays(370);

    private const long ChargebackFeeMinor = 2000;
    private const long WeeklyBillingMinor = 250;

    /// <summary>How the next order opened in this scope will be paid.</summary>
    public DemoPayment NextPayment { get; set; }

    public string Key => PlatformKey;

    public bool IsConfigured => true;

    /// <summary>The payment page is the buyer's way back, on whichever host they are: a story's host is only configured.</summary>
    public Task<PlatformOrderSession> CreateOrderAsync(PlatformOrderRequest request, CancellationToken ct = default) =>
        Task.FromResult(new PlatformOrderSession(
            $"{PlatformKey}-{NextPayment}-{request.OrderId:N}", new Uri(request.ReturnUrl.PathAndQuery, UriKind.Relative)));

    public async Task<PlatformOrderStatus> GetStatusAsync(string platformOrderId, CancellationToken ct = default)
    {
        var payment = PaymentOf(platformOrderId);
        var order = await repository.GetOrderByPlatformIdAsync(PlatformKey, platformOrderId, ct)
            ?? throw new TicketingPlatformException($"The demo platform holds no order {platformOrderId}.");
        switch (payment)
        {
            // Closed in Humans is closed here, or opening the order's page would revive it.
            case DemoPayment.Unpaid or DemoPayment.PaidTooLate:
                return new PlatformOrderStatus(StateOf(order), null, null, null);
            case DemoPayment.TransferOnItsWay:
                return new PlatformOrderStatus(PlatformOrderState.Processing, null, MethodOf(payment), null);
            case DemoPayment.DebitReturned:
                return new PlatformOrderStatus(PlatformOrderState.Failed, null, MethodOf(payment), null);
        }

        // No payment time: Tickets then uses its own clock, which the story sets.
        return new PlatformOrderStatus(PlatformOrderState.Paid, FeeOf(payment, order.TotalMinor), MethodOf(payment), PaidAt: null,
            RefundedMinor: Sent(await repository.GetRefundsAsync(order.Id, ct)).Sum(r => r.AmountMinor),
            ChargedBackMinor: payment == DemoPayment.Disputed ? order.TotalMinor : 0);
    }

    public Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default)
    {
        var id = $"{PlatformKey}-refund-{request.RefundId:N}";
        return Task.FromResult(PaymentOf(request.PlatformOrderId) switch
        {
            // .invalid never resolves, so the link reaches nobody.
            DemoPayment.Transfer => new RefundResult(RefundState.ManualRequired, null, null, new Uri("https://demo-platform.invalid/refunds")),
            DemoPayment.Debit => new RefundResult(RefundState.Pending, id, null),
            DemoPayment.RefundDeclined => new RefundResult(RefundState.Failed, id, "The card was closed."),
            _ => new RefundResult(RefundState.Succeeded, id, null),
        });
    }

    public async Task CancelAsync(string platformOrderId, CancellationToken ct = default)
    {
        if ((await GetStatusAsync(platformOrderId, ct)).State is PlatformOrderState.Paid or PlatformOrderState.Processing)
            throw new TicketingPlatformException($"Order {platformOrderId} is already paid.");
    }

    public Task ErasePersonalDataAsync(string platformOrderId, string email, CancellationToken ct = default) => Task.CompletedTask;

    public Task EraseEventPersonalDataAsync(string? platformEventRef, CancellationToken ct = default) => Task.CompletedTask;

    public PlatformSetup Setup { get; } = new(
        "Demo platform", "Inside Humans, on demo hosts only", AdminUrl: null, Settings: [], WebhookPath: null,
        [
            "Takes no money and calls nothing: an order counts as paid as soon as the buyer comes back.",
            "Some of its orders are wrong on purpose, so the reconciliation has differences to show. They are never mailed to the ticketing team.",
        ]);

    public Task<IReadOnlyList<PlatformFinding>> CheckAsync(string? platformEventRef, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PlatformFinding>>(platformEventRef is null
            ? [new PlatformFinding(true, "Answers from inside Humans.")]
            :
            [
                new PlatformFinding(true, "Answers from inside Humans."),
                new PlatformFinding(false, $"Has no event {platformEventRef}: the demo platform keeps no events, so leave the platform's event empty."),
            ]);

    public string? EventRefOf(string platformOrderId) => null;

    public async Task<IReadOnlyList<PlatformOrderSummary>> ListOrdersAsync(
        string? platformEventRef, Instant from, Instant to, CancellationToken ct = default)
    {
        RequireReadable(from, to);
        var listed = new List<PlatformOrderSummary>();
        var sales = await SalesAsync(ct);
        foreach (var sale in sales)
        {
            var o = sale.Order;
            var summary = new PlatformOrderSummary(o.PlatformOrderId!, o.Id, o.CreatedAt, StateOf(o),
                o.TotalMinor, o.Lines.Count(l => l.Kind == OrderLineKind.Ticket), Sent(sale.Refunds).Sum(r => r.AmountMinor), o.ChargedBackMinor);
            listed.Add(sale.Payment switch
            {
                DemoPayment.RecordedElsewhere => summary with { PlatformOrderId = $"{o.PlatformOrderId}-b" },
                DemoPayment.TotalOff => summary with { TotalMinor = OffTotal(o) },
                DemoPayment.RefundedThere => summary with { RefundedMinor = o.TotalMinor },
                DemoPayment.DisputedThere => summary with { ChargedBackMinor = o.TotalMinor },
                DemoPayment.TicketCountOff => summary with { TicketCount = summary.TicketCount + 1 },
                DemoPayment.PaidTooLate when !o.IsOpen => summary with { State = PlatformOrderState.Paid },
                _ => summary,
            });
            if (sale.Payment == DemoPayment.BilledTwice)
                listed.Add(summary with { PlatformOrderId = $"{o.PlatformOrderId}-b", CreatedAt = o.CreatedAt + Duration.FromMinutes(1) });
        }

        if (sales.Count > 0)
        {
            var first = sales[0].Order;
            var there = new PlatformOrderSummary($"{PlatformKey}-made-there", null, first.CreatedAt + Duration.FromHours(5),
                PlatformOrderState.Paid, first.TotalMinor, 1, 0, 0);
            listed.Add(there);
            listed.Add(there with { PlatformOrderId = $"{PlatformKey}-other-instance", HumansOrderId = OtherInstanceOrder(first) });
        }
        return [.. listed.Where(o => o.CreatedAt >= from && o.CreatedAt < to)];
    }

    /// <summary>
    /// Every payment, refund and chargeback of the sales, a payment without an order, another instance's, and a payout
    /// for each full week since the first: the second does not send what it contains, the third failed, the fourth was made by hand.
    /// </summary>
    public async Task<PaymentLedger?> GetPaymentLedgerAsync(Instant from, Instant to, CancellationToken ct = default)
    {
        RequireReadable(from, to);
        var sales = await SalesAsync(ct);
        if (sales.Count == 0)
            return new PaymentLedger([], []);

        var first = sales[0].Order;
        var entries = sales.SelectMany(Movements).ToList();
        entries.Add(Entry("made-there", first.CreatedAt + Duration.FromHours(5), PaymentLedgerEntryKind.Charge,
            first.TotalMinor, CardFee(first.TotalMinor), null, "Sale made in the platform's own dashboard"));
        entries.Add(Entry("other-instance", first.CreatedAt + Duration.FromHours(5), PaymentLedgerEntryKind.Charge,
            first.TotalMinor, CardFee(first.TotalMinor), OtherInstanceOrder(first), null));

        var payouts = new List<PaymentPayout>();
        var week = Duration.FromDays(7);
        var now = clock.GetCurrentInstant();
        for (var (start, n) = (first.CreatedAt, 1); start + week <= now; start += week, n++)
        {
            var end = start + week;
            entries.Add(Entry($"billing-{n}", end - Duration.FromHours(1), PaymentLedgerEntryKind.Fee, -WeeklyBillingMinor, 0, null, "Weekly billing"));
            var contents = entries.Where(e => e.CreatedAt >= start && e.CreatedAt < end && e.Kind != PaymentLedgerEntryKind.Payout).ToList();
            var net = contents.Sum(e => e.AmountMinor - e.FeeMinor);
            if (net <= 0)
                continue;
            var id = $"{PlatformKey}-payout-{n}";
            entries.Add(Entry($"payout-{n}", end, PaymentLedgerEntryKind.Payout, -net, 0, null, "Payout to the bank"));
            if (n == 3)
                entries.Add(Entry($"payout-{n}-back", end + Duration.FromDays(1), PaymentLedgerEntryKind.Payout, net, 0, null, "Payout returned by the bank"));
            payouts.Add(new PaymentPayout(id, end, end + Duration.FromDays(2), net, n == 3 ? "failed" : "paid",
                n switch { 2 => net - WeeklyBillingMinor, 4 => null, _ => net }, contents.Count));
        }

        bool InPeriod(Instant at) => at >= from && at < to;
        return new PaymentLedger([.. entries.Where(e => InPeriod(e.CreatedAt))], [.. payouts.Where(p => InPeriod(p.CreatedAt))]);
    }

    private static IEnumerable<PaymentLedgerEntry> Movements(Sale sale)
    {
        var (o, payment) = (sale.Order, sale.Payment);
        var id = o.Id.ToString("N");
        var paidAt = o.PaidAt ?? o.CreatedAt + Duration.FromHours(3);
        if (payment == DemoPayment.DebitReturned)
        {
            yield return Entry(id, paidAt, PaymentLedgerEntryKind.Charge, o.TotalMinor, 0, o.Id, "Bank debit");
            yield return Entry($"{id}-returned", paidAt + Duration.FromDays(3), PaymentLedgerEntryKind.Charge, -o.TotalMinor, 0, o.Id, "Bank debit returned unpaid");
            yield break;
        }
        if (o.State != TicketCheckoutOrderState.Paid && !(payment == DemoPayment.PaidTooLate && !o.IsOpen))
            yield break;

        var fee = FeeOf(payment, o.TotalMinor);
        yield return Entry(id, paidAt, PaymentLedgerEntryKind.Charge, payment == DemoPayment.TotalOff ? OffTotal(o) : o.TotalMinor,
            payment == DemoPayment.FeeOff ? fee + 30 : fee, o.Id, null);
        foreach (var refund in Sent(sale.Refunds))
            yield return Entry(refund.Id.ToString("N"), refund.CreatedAt, PaymentLedgerEntryKind.Refund, -refund.AmountMinor, 0, o.Id, null);
        if (payment == DemoPayment.RefundedThere)
            yield return Entry($"{id}-refund", paidAt + Duration.FromDays(1), PaymentLedgerEntryKind.Refund, -o.TotalMinor, 0, o.Id, "Refunded in the platform's own dashboard");
        if (payment is DemoPayment.Disputed or DemoPayment.DisputedThere)
            yield return Entry($"{id}-dispute", paidAt + Duration.FromDays(2), PaymentLedgerEntryKind.Chargeback, -o.TotalMinor, ChargebackFeeMinor, o.Id, "Chargeback");
    }

    /// <summary>An order opened on this platform, oldest first.</summary>
    private sealed record Sale(TicketCheckoutOrder Order, DemoPayment Payment, IReadOnlyList<TicketCheckoutRefund> Refunds);

    private async Task<IReadOnlyList<Sale>> SalesAsync(CancellationToken ct)
    {
        var sales = new List<Sale>();
        foreach (var ticketing in await repository.ListTicketingSettingsAsync(ct))
        {
            var refunds = (await repository.GetRefundsForSettingsAsync(ticketing.Id, ct)).ToLookup(r => r.OrderId);
            sales.AddRange((await repository.GetOrdersForSettingsAsync(ticketing.Id, ct))
                .Where(o => string.Equals(o.PlatformKey, PlatformKey, StringComparison.Ordinal) && o.PlatformOrderId is not null)
                .Select(o => new Sale(o, PaymentOf(o.PlatformOrderId!), [.. refunds[o.Id]])));
        }
        return [.. sales.OrderBy(s => s.Order.CreatedAt)];
    }

    internal static DemoPayment PaymentOf(string platformOrderId) =>
        platformOrderId.Split('-') is [PlatformKey, var name, ..] && Enum.TryParse<DemoPayment>(name, out var payment)
            ? payment
            : throw new TicketingPlatformException($"The demo platform never opened {platformOrderId}.");

    private static void RequireReadable(Instant from, Instant to)
    {
        if (to - from > LongestPeriod)
            throw new TicketingPlatformException("the demo platform lists at most a year at a time.");
    }

    private static PlatformOrderState StateOf(TicketCheckoutOrder order) => order.State switch
    {
        TicketCheckoutOrderState.Paid => PlatformOrderState.Paid,
        TicketCheckoutOrderState.Failed => PlatformOrderState.Failed,
        TicketCheckoutOrderState.Expired => PlatformOrderState.Expired,
        TicketCheckoutOrderState.Cancelled => PlatformOrderState.Cancelled,
        TicketCheckoutOrderState.Processing => PlatformOrderState.Processing,
        _ => PlatformOrderState.Pending,
    };

    /// <summary>Stripe's names for the payment methods, as the real platforms report them.</summary>
    private static string MethodOf(DemoPayment payment) => payment switch
    {
        DemoPayment.Transfer or DemoPayment.TransferOnItsWay => "customer_balance",
        DemoPayment.Debit or DemoPayment.DebitReturned => "sepa_debit",
        _ => "card",
    };

    private static long FeeOf(DemoPayment payment, long totalMinor) => payment switch
    {
        DemoPayment.Transfer => 0,
        DemoPayment.Debit => 35,
        _ => CardFee(totalMinor),
    };

    private static long CardFee(long totalMinor) => (totalMinor * 15 / 1000) + 25;

    private static long OffTotal(TicketCheckoutOrder order) => order.TotalMinor + 500;

    private static IEnumerable<TicketCheckoutRefund> Sent(IEnumerable<TicketCheckoutRefund> refunds) =>
        refunds.Where(r => r.State == RefundState.Succeeded);

    /// <summary>An order id this database never held, the same on every read.</summary>
    private static Guid OtherInstanceOrder(TicketCheckoutOrder first) => new([.. first.Id.ToByteArray().Reverse()]);

    private static PaymentLedgerEntry Entry(
        string id, Instant at, PaymentLedgerEntryKind kind, long amountMinor, long feeMinor, Guid? orderId, string? description) =>
        new($"{PlatformKey}-{id}", at, kind, amountMinor, feeMinor, orderId, description);
}
