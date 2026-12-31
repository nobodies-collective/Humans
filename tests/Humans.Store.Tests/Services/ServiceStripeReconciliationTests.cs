using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Camps.Contracts;
using Humans.Settings.Contracts;
using Humans.Store.Contracts;
using Humans.Teams.Contracts;
using Humans.Store.Data;
using Humans.Store.Domain;
using Humans.Store.Jobs;
using Humans.Store.Models;
using Humans.Store.Services;
using Humans.Store.Services.Dtos;
using Humans.Stripe.Contracts;
using Humans.Holded.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Store.Tests.Services;

public class ServiceStripeReconciliationTests
{
    private FakeCurrentUserContext Caller { get; } = new();

    private readonly IStoreRepository _repo = Substitute.For<IStoreRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ICampService _campService = Substitute.For<ICampService>();
    private readonly ITeamService _teams = Substitute.For<ITeamService>();
    private readonly ISettingsService _shifts = Substitute.For<ISettingsService>();
    private readonly IStripeService _stripe = Substitute.For<IStripeService>();
    private readonly FakeClock _clock = new(Instant.FromUtc(2026, 6, 4, 12, 0));
    private readonly IHoldedService _holded = Substitute.For<IHoldedService>();
    private readonly Service _service;

    /// <summary>What is on the Store's Stripe account. Null: it can't be read.</summary>
    private List<StoreTransactionData>? _transactions = [];

    public ServiceStripeReconciliationTests()
    {
        var storeBurn = StoreTestEvents.Active;
        _shifts.GetActiveEventSettings().Returns(storeBurn);
        _shifts.GetAllEventSettingsAsync(Arg.Any<CancellationToken>()).Returns([storeBurn, StoreTestEvents.LastYear]);
        // Mapping-chain stubs so GetOrderAsync resolves without throwing.
        _repo.GetAllProductsForEventAsync(Arg.Any<StoreEventKey>(), Arg.Any<CancellationToken>())
            .Returns(new List<Product>());
        _repo.GetProductsByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Product>());
        _repo.GetRecordedStripeRefundsAsync(Arg.Any<CancellationToken>()).Returns([]);
        _stripe.ListStoreTransactionsAsync(Arg.Any<CancellationToken>()).Returns(_ => _transactions);
        _service = new Service(
            _repo, _audit, Substitute.For<IAuditViewerService>(), _campService, _teams, Substitute.For<Humans.Permissions.Contracts.IPermissionService>(), _clock, _shifts, _stripe,
            new CatalogService(_repo, _audit, _clock, _holded, new StoreEvents(_shifts, _clock), TestStoreCaller.Create(Caller), NullLogger<CatalogService>.Instance),
            new StoreEvents(_shifts, _clock), TestStoreCaller.Create(Caller), NullLogger<Service>.Instance);
    }

    private static Order CampOrder(Guid id) => new()
    {
        Id = id,
        CampSeasonId = Guid.NewGuid(),
        TeamId = null,
        EventSettingsId = StoreTestEvents.Active.Id,
        State = OrderState.Open,
        Lines = [],
        Payments = [],
    };

    private static Order TeamOrder(Guid id) => new()
    {
        Id = id,
        CampSeasonId = null,
        TeamId = Guid.NewGuid(),
        EventSettingsId = StoreTestEvents.Active.Id,
        State = OrderState.Open,
        Lines = [],
        Payments = [],
    };

    private static StoreCheckoutSessionData Session(
        string sessionId, Guid? orderId, string? pi, decimal? amount, string status) =>
        new(sessionId, orderId, pi, amount, status, Instant.FromUtc(2026, 6, 1, 9, 0));

    private static StoreTransactionData Transaction(
        string category, decimal amount, string source, string? pi = null, string? refundStatus = null) =>
        new($"txn_{source}_{category}", Instant.FromUtc(2026, 6, 1, 9, 0), category, amount, "EUR", null, source, refundStatus, pi);

    private static StoreTransactionData Charged(string pi, decimal amount) => Transaction("charge", amount, $"ch_{pi}", pi);

    [HumansFact]
    public async Task GetStripeReconciliationAsync_Charges_EachClassified()
    {
        var recordedOrder = Guid.NewGuid();
        var missingOrder = Guid.NewGuid();
        var teamOrder = Guid.NewGuid();

        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreCheckoutSessionData>
        {
            Session("cs_recorded", recordedOrder, "pi_recorded", 100m, "paid"),
            Session("cs_missing", missingOrder, "pi_missing", 1800m, "paid"),
            Session("cs_team", teamOrder, "pi_team", 50m, "paid"),
            Session("cs_nometa", null, "pi_nometa", 75m, "paid"),
            Session("cs_unpaid", missingOrder, null, 200m, "unpaid"),
        });
        _transactions = [Charged("pi_recorded", 100m), Charged("pi_missing", 1800m), Charged("pi_team", 50m), Charged("pi_nometa", 75m), Charged("pi_no_checkout", 5m)];
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>
        {
            new("pi_recorded", recordedOrder, 100m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Paid),
        });
        _repo.GetOrderWithLinesAsync(recordedOrder, Arg.Any<CancellationToken>()).Returns(CampOrder(recordedOrder));
        _repo.GetOrderWithLinesAsync(missingOrder, Arg.Any<CancellationToken>()).Returns(CampOrder(missingOrder));
        _repo.GetOrderWithLinesAsync(teamOrder, Arg.Any<CancellationToken>()).Returns(TeamOrder(teamOrder));

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Should().Contain(r => r.Reference == "pi_recorded" && r.Status == StripeReconciliationStatus.Recorded);
        report.Rows.Should().Contain(r => r.Reference == "pi_missing" && r.Status == StripeReconciliationStatus.Missing);
        report.Rows.Should().Contain(r => r.Reference == "pi_team" && r.Status == StripeReconciliationStatus.Unmatched);
        report.Rows.Should().Contain(r => r.Reference == "pi_nometa" && r.Status == StripeReconciliationStatus.Unmatched);
        report.Rows.Should().Contain(r => r.Reference == "pi_no_checkout" && r.Status == StripeReconciliationStatus.Unmatched);
        report.Rows.Should().Contain(r => r.Reference == null && r.OrderId == missingOrder && r.AmountEur == 200m && r.Status == StripeReconciliationStatus.Unpaid);
        report.MissingCount.Should().Be(1);
        report.MissingTotalEur.Should().Be(1800m);
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_PaidButPendingHere_NeedsReview()
    {
        var order = Guid.NewGuid();
        // Stripe shows the session as paid, but the local row is still Pending (the
        // async_payment_succeeded webhook hasn't landed) — must not present as plain Recorded.
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreCheckoutSessionData>
        {
            Session("cs_pending", order, "pi_pending", 100m, "paid"),
        });
        _transactions = [Charged("pi_pending", 100m)];
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>
        {
            new("pi_pending", order, 100m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Pending),
        });
        _repo.GetOrderWithLinesAsync(order, Arg.Any<CancellationToken>()).Returns(CampOrder(order));

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Should().ContainSingle()
            .Which.Status.Should().Be(StripeReconciliationStatus.SettledInStripe);
        report.IsReconciled.Should().BeFalse();
        report.MissingCount.Should().Be(0);
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_FailedLocalPayment_IsNotReconciled()
    {
        var order = Guid.NewGuid();
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreCheckoutSessionData>
        {
            Session("cs_failed", order, "pi_failed", 100m, "paid"),
        });
        _transactions = [Charged("pi_failed", 100m)];
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>
        {
            new("pi_failed", order, 100m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Failed),
        });
        _repo.GetOrderWithLinesAsync(order, Arg.Any<CancellationToken>()).Returns(CampOrder(order));

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Should().ContainSingle().Which.Status.Should().Be(StripeReconciliationStatus.RecordedFailed,
            "a failed payment contributes nothing to the balance even when Stripe reports it as paid");
        report.IsReconciled.Should().BeFalse();
        report.MissingCount.Should().Be(0, "a conflicting existing payment must not be automatically recorded again");
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_PaymentUnknownToStripe_IsFlagged()
    {
        var order = Guid.NewGuid();
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreCheckoutSessionData>());
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>
        {
            new("pi_orphan", order, 500m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Paid),
        });
        _repo.GetOrderWithLinesAsync(order, Arg.Any<CancellationToken>()).Returns(CampOrder(order));

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Should().ContainSingle().Which.Should().Match<StripeReconciliationRow>(r =>
            r.Reference == "pi_orphan" && r.AmountEur == 500m && r.Status == StripeReconciliationStatus.NotInStripe);
        report.IsReconciled.Should().BeFalse();
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_Health_FlagsSurfaced()
    {
        _stripe.IsStoreWebhookConfigured.Returns(false);
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreCheckoutSessionData>());
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>());

        var report = await _service.GetStripeReconciliationAsync();

        report.IsReconciled.Should().BeTrue();
        report.WebhookConfigured.Should().BeFalse();
        report.CheckoutsQueried.Should().BeTrue();
        report.StripeQueried.Should().BeTrue();
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_StripeUnavailable_ListsRecordedUnchecked()
    {
        var order = Guid.NewGuid();
        // Stripe could not be queried (key unset or missing read scope) → null, not empty list.
        _transactions = null;
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<StoreCheckoutSessionData>?)null);
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>
        {
            new("pi_x", order, 500m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Paid),
        });

        var report = await _service.GetStripeReconciliationAsync();

        report.StripeQueried.Should().BeFalse();
        report.IsReconciled.Should().BeFalse();
        report.Rows.Should().ContainSingle().Which.Status.Should().Be(StripeReconciliationStatus.Recorded, "nothing says it is absent from Stripe");
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_TransactionsUnreadable_MissingPaymentStillListed()
    {
        var order = Guid.NewGuid();
        _transactions = null;
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns([Session("cs", order, "pi_missing", 80m, "paid")]);
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns([]);
        _repo.GetOrderWithLinesAsync(order, Arg.Any<CancellationToken>()).Returns(CampOrder(order));

        (await _service.GetStripeReconciliationAsync()).MissingTotalEur.Should().Be(80m);
    }

    [HumansTheory]
    [Xunit.InlineData((int)PaymentStatus.Pending, (int)StripeReconciliationStatus.SettledInStripe)]
    [Xunit.InlineData((int)PaymentStatus.Failed, (int)StripeReconciliationStatus.RecordedFailed)]
    public async Task GetStripeReconciliationAsync_TransactionsUnreadable_CheckoutStillCompared(int here, int expected)
    {
        var order = OrderWithRefunds([], inStripe: null);
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(
            [new RecordedStripePayment(Charge, order, 500m, Instant.FromUtc(2026, 5, 1, 0, 0), (PaymentStatus)here)]);

        (await _service.GetStripeReconciliationAsync()).Rows.Should().ContainSingle()
            .Which.Status.Should().Be((StripeReconciliationStatus)expected);
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_CheckoutsUnreadable_DebitStaysPending()
    {
        var order = OrderWithRefunds([], []);
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns((IReadOnlyList<StoreCheckoutSessionData>?)null);
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(
            [new RecordedStripePayment(Charge, order, 500m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Pending)]);

        (await _service.GetStripeReconciliationAsync()).Rows.Should().ContainSingle()
            .Which.Status.Should().Be(StripeReconciliationStatus.Pending, "nothing says the bank has paid");
    }

    private const string Charge = "pi_paid";

    /// <summary>A camp order with one recorded payment, and the refunds each side has for it.</summary>
    private Guid OrderWithRefunds(
        IReadOnlyList<(string Reference, decimal Amount, PaymentStatus Status)> here,
        IReadOnlyList<StoreRefundData>? inStripe)
    {
        var id = Guid.NewGuid();
        var paidAt = Instant.FromUtc(2026, 5, 1, 0, 0);
        var order = CampOrder(id);
        order.Payments =
        [
            new Payment { Id = Guid.NewGuid(), OrderId = id, AmountEur = 500m, MethodName = PaymentMethod.Stripe, StripePaymentIntentId = Charge },
            .. here.Select(r => new Payment
            {
                Id = Guid.NewGuid(), OrderId = id, AmountEur = r.Amount, MethodName = PaymentMethod.Refund, ExternalRef = r.Reference, Status = r.Status,
            }),
        ];
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns([Session("cs", id, Charge, 500m, "paid")]);
        _stripe.ListStoreRefundsAsync(Charge, Arg.Any<CancellationToken>()).Returns(inStripe);
        _transactions = inStripe is null ? null
            : [Charged(Charge, 500m), .. inStripe.Select(r => Transaction("refund", -r.AmountEur, r.RefundId, r.PaymentIntentId, r.Status))];
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>())
            .Returns([new RecordedStripePayment(Charge, id, 500m, paidAt, PaymentStatus.Paid)]);
        _repo.GetRecordedStripeRefundsAsync(Arg.Any<CancellationToken>())
            .Returns([.. here.Select(r => new RecordedStripeRefund(r.Reference, id, r.Amount, paidAt, r.Status))]);
        _repo.GetOrderWithLinesAsync(id, Arg.Any<CancellationToken>()).Returns(order);
        return id;
    }

    private static StoreRefundData StripeRefund(string id, decimal amount, string status, string pi = Charge) =>
        new(id, pi, amount, status, Instant.FromUtc(2026, 5, 20, 0, 0));

    [HumansTheory]
    [Xunit.InlineData((int)PaymentStatus.Paid, "succeeded", (int)StripeReconciliationStatus.Recorded, false)]
    [Xunit.InlineData((int)PaymentStatus.Pending, "pending", (int)StripeReconciliationStatus.Pending, false)]
    [Xunit.InlineData((int)PaymentStatus.Paid, "pending", (int)StripeReconciliationStatus.Pending, false)]
    [Xunit.InlineData((int)PaymentStatus.Pending, "succeeded", (int)StripeReconciliationStatus.SettledInStripe, true)]
    [Xunit.InlineData((int)PaymentStatus.Paid, "failed", (int)StripeReconciliationStatus.FailedInStripe, true)]
    [Xunit.InlineData((int)PaymentStatus.Failed, "canceled", (int)StripeReconciliationStatus.Failed, false)]
    [Xunit.InlineData((int)PaymentStatus.Failed, "succeeded", (int)StripeReconciliationStatus.RecordedFailed, true)]
    [Xunit.InlineData((int)PaymentStatus.Paid, null, (int)StripeReconciliationStatus.NotInStripe, true)]
    public async Task GetStripeReconciliationAsync_RecordedRefund_ComparedWithStripe(
        int here, string? inStripe, int expected, bool needsReview)
    {
        var order = OrderWithRefunds([("pyr_1", -40m, (PaymentStatus)here)],
            inStripe is null ? [] : [StripeRefund("pyr_1", 40m, inStripe)]);

        var report = await _service.GetStripeReconciliationAsync();

        var row = report.Rows.Should().ContainSingle(r => r.Kind == StripeRowKind.Refund).Which;
        row.Should().Match<StripeReconciliationRow>(r => r.Reference == "pyr_1" && r.AmountEur == -40m && r.OrderId == order);
        row.Status.Should().Be((StripeReconciliationStatus)expected);
        row.RequiresReview.Should().Be(needsReview);
        report.IsReconciled.Should().Be(!needsReview);
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_UnrecordedRefund_IsMissing()
    {
        var order = OrderWithRefunds([],
        [
            StripeRefund("re_missing", 40m, "succeeded"),
            StripeRefund("re_failed", 10m, "failed"),
            StripeRefund("re_unknown", 5m, "succeeded", pi: "pi_elsewhere"),
        ]);

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Where(r => r.Kind == StripeRowKind.Refund).Select(r => (r.Reference, r.AmountEur, r.OrderId, r.Status)).Should().BeEquivalentTo(
        [
            ("re_missing", (decimal?)-40m, (Guid?)order, StripeReconciliationStatus.Missing),
            ("re_unknown", -5m, null, StripeReconciliationStatus.Unmatched),
            ("re_failed", -10m, order, StripeReconciliationStatus.Failed),
        ]);
        report.MissingCount.Should().Be(0, "that count is for the button that records payments");
    }

    [HumansTheory]
    [Xunit.InlineData(4, false)]
    [Xunit.InlineData(40, true)]
    public async Task GetStripeReconciliationAsync_RefundRecordedWrong_IsMismatch(int amount, bool otherOrder)
    {
        var paidOrder = OrderWithRefunds([("re_1", -amount, PaymentStatus.Paid)], [StripeRefund("re_1", 40m, "succeeded")]);
        if (otherOrder)
            _repo.GetRecordedStripeRefundsAsync(Arg.Any<CancellationToken>()).Returns(
                [new RecordedStripeRefund("re_1", Guid.NewGuid(), -amount, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Paid)]);

        var report = await _service.GetStripeReconciliationAsync();

        var row = report.Rows.Should().ContainSingle(r => r.Kind == StripeRowKind.Refund).Which;
        row.Status.Should().Be(StripeReconciliationStatus.Mismatch);
        row.StripeAmountEur.Should().Be(-40m);
        row.StripeOrderId.Should().Be(paidOrder);
        (row.OrderId != row.StripeOrderId).Should().Be(otherOrder);
        report.IsReconciled.Should().BeFalse();
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_FailedRefundRecordedWrong_IsFailed()
    {
        OrderWithRefunds([("re_1", -4m, PaymentStatus.Paid)], [StripeRefund("re_1", 40m, "failed")]);

        var row = (await _service.GetStripeReconciliationAsync()).Rows.Single(r => r.Kind == StripeRowKind.Refund);

        row.Status.Should().Be(StripeReconciliationStatus.FailedInStripe);
        row.StripeAmountEur.Should().Be(0m);
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_RefundRecordedTwice_IsFlaggedOnce()
    {
        var order = OrderWithRefunds([("re_1", -40m, PaymentStatus.Paid)], [StripeRefund("re_1", 40m, "succeeded")]);
        var paidAt = Instant.FromUtc(2026, 5, 1, 0, 0);
        _repo.GetRecordedStripeRefundsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new RecordedStripeRefund("re_1", Guid.NewGuid(), -40m, paidAt, PaymentStatus.Paid),
            new RecordedStripeRefund("re_1", order, -40m, paidAt + Duration.FromDays(1), PaymentStatus.Paid),
        ]);

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Where(r => r.Kind == StripeRowKind.Refund).Select(r => (r.OrderId == order, r.Status, r.StripeAmountEur)).Should().Equal(
            (true, StripeReconciliationStatus.Recorded, -40m), (false, StripeReconciliationStatus.Duplicate, 0m));
        report.IsReconciled.Should().BeFalse();
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_FailedOnWrongOrder_IsMismatch()
    {
        OrderWithRefunds([("re_1", -40m, PaymentStatus.Paid)], [StripeRefund("re_1", 40m, "failed")]);
        _repo.GetRecordedStripeRefundsAsync(Arg.Any<CancellationToken>()).Returns(
            [new RecordedStripeRefund("re_1", Guid.NewGuid(), -40m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Paid)]);

        var row = (await _service.GetStripeReconciliationAsync()).Rows.Single(r => r.Kind == StripeRowKind.Refund);

        row.Status.Should().Be(StripeReconciliationStatus.Mismatch);
        row.NeedsRefundCheck.Should().BeFalse("the check on that order never sees another order's refund");
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_OtherMovements_NoneDropped()
    {
        var order = OrderWithRefunds([("du_known", -30m, PaymentStatus.Paid)], []);
        _transactions!.AddRange(
        [
            Transaction("dispute", -30m, "du_known", Charge),
            Transaction("dispute", -50m, "du_new", Charge),
            Transaction("dispute", -20m, "du_won", Charge),
            Transaction("dispute_reversal", 20m, "du_won", Charge),
            Transaction("payout", -300m, "po_1"),
            Transaction("payout_minimum_balance_release", 25m, "release_1"),
            Transaction("fee", -2m, "fee_1"),
            Transaction("something_new", -9m, "x_1"),
        ]);

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Where(r => r.Kind != StripeRowKind.Payment).Select(r => (r.Reference, r.Kind, r.Status, r.StripeAmountEur)).Should().BeEquivalentTo(
        [
            ("du_known", StripeRowKind.Chargeback, StripeReconciliationStatus.Recorded, -30m),
            ("du_new", StripeRowKind.Chargeback, StripeReconciliationStatus.Missing, -50m),
            ("du_won", StripeRowKind.Chargeback, StripeReconciliationStatus.Failed, 0m),
            ("po_1", StripeRowKind.Other, StripeReconciliationStatus.StripeOnly, -300m),
            ("release_1", StripeRowKind.Other, StripeReconciliationStatus.StripeOnly, 25m),
            ("fee_1", StripeRowKind.Other, StripeReconciliationStatus.StripeOnly, -2m),
            ("x_1", StripeRowKind.Other, StripeReconciliationStatus.Unmatched, -9m),
        ]);
        report.Rows.Sum(r => r.StripeAmountEur).Should().Be(_transactions.Sum(t => t.Amount), "every transaction is placed exactly once");
        report.Rows.Should().ContainSingle(r => r.Status == StripeReconciliationStatus.Missing).Which.OrderId.Should().Be(order);
        new PaymentsViewModel(report, PaymentsView.StripeOnly).Rows.Select(r => r.Reference).Should().BeEquivalentTo("po_1", "release_1", "fee_1");
        new PaymentsViewModel(report, PaymentsView.All).Rows.Select(r => r.Reference).Should().NotContain(["po_1", "release_1", "fee_1"]).And.Contain("x_1");
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_ForeignCurrency_NeedsReviewOnly()
    {
        OrderWithRefunds([], []);
        _transactions!.Add(Charged("pi_pounds", 420m) with { Currency = "GBP", Description = "A donation" });

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Should().ContainSingle(r => r.RequiresReview).Which.Should().Match<StripeReconciliationRow>(r =>
            r.AmountEur == null && r.StripeAmountEur == 0m && r.Description == "420.00 GBP, A donation");
    }

    [HumansTheory]
    [Xunit.InlineData((int)PaymentStatus.Pending, false, (int)StripeReconciliationStatus.Pending)]
    [Xunit.InlineData((int)PaymentStatus.Failed, true, (int)StripeReconciliationStatus.Failed)]
    [Xunit.InlineData((int)PaymentStatus.Paid, true, (int)StripeReconciliationStatus.FailedInStripe)]
    public async Task GetStripeReconciliationAsync_BankDebit_FollowsStripe(int here, bool bounced, int expected)
    {
        var order = OrderWithRefunds([], []);
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns([Session("cs", order, Charge, 500m, "unpaid")]);
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(
            [new RecordedStripePayment(Charge, order, 500m, Instant.FromUtc(2026, 5, 1, 0, 0), (PaymentStatus)here)]);
        if (bounced) _transactions!.Add(Transaction("charge_failure", -500m, "pyr_bounced", Charge));

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Should().ContainSingle("the checkout is not listed again as unpaid").Which.Status.Should().Be((StripeReconciliationStatus)expected);
        var page = new PaymentsViewModel(report, PaymentsView.All);
        page.PaidIn.Should().BeEmpty("nothing was collected");
        page.PendingInCount.Should().Be(bounced ? 0 : 1);
    }

    [HumansTheory]
    [Xunit.InlineData("succeeded", (int)PaymentStatus.Paid)]
    [Xunit.InlineData("failed", (int)PaymentStatus.Failed)]
    public async Task SettleStripeRefundsAsync_FinishedRefund_FollowsStripe(string inStripe, int expected)
    {
        var order = OrderWithRefunds([("pyr_1", -40m, PaymentStatus.Pending)],
            [StripeRefund("pyr_1", 40m, inStripe), StripeRefund("re_new", 10m, "succeeded")]);
        var stale = (await _repo.GetOrderWithLinesAsync(order))!.Payments.Single(p => p.ExternalRef is "pyr_1");

        var report = await _service.SettleStripeRefundsAsync();

        await _repo.Received(1).UpdatePaymentStatusAsync(stale.Id, (PaymentStatus)expected, Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().AddPaymentAsync(Arg.Any<Payment>(), Arg.Any<CancellationToken>());
        report.Rows.Should().Contain(r => r.Reference == "re_new" && r.Status == StripeReconciliationStatus.Missing);
    }

    [HumansTheory]
    [Xunit.InlineData(true, "re_1", false)]
    [Xunit.InlineData(true, "re_other", true)]
    [Xunit.InlineData(false, "re_1", true)]
    public async Task StripeCheckJob_Difference_LogsError(bool isReadable, string recorded, bool logsError)
    {
        OrderWithRefunds([(recorded, -40m, PaymentStatus.Paid)], isReadable ? [StripeRefund("re_1", 40m, "succeeded")] : null);
        _stripe.IsStoreCheckoutConfigured.Returns(true);
        var logger = Substitute.For<ILogger<StripeCheckJob>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);

        await new StripeCheckJob(_service, _stripe, logger).ExecuteAsync();

        logger.ReceivedCalls().Any(c => c.GetMethodInfo().Name is "Log" && c.GetArguments()[0] is LogLevel.Error).Should().Be(logsError);
    }

    [HumansFact]
    public async Task RecordAllStripeRefundsAsync_RefundsUnreadable_IsRefused()
    {
        OrderWithRefunds([("re_1", -40m, PaymentStatus.Pending)], inStripe: null);

        var result = await _service.As(Caller, Guid.NewGuid()).RecordAllStripeRefundsAsync();

        result.IsProblem.Should().BeTrue();
        result.Message.Should().StartWith("Couldn't read refunds");
    }

    [HumansFact]
    public async Task RecordAllStripeRefundsAsync_RefusedOrder_IsNamed()
    {
        var order = OrderWithRefunds([(Charge, -40m, PaymentStatus.Paid)], [StripeRefund("re_1", 40m, "succeeded")]);
        var label = (await _service.GetOrderAsync(order))!.CounterpartyDisplayName;

        var result = await _service.As(Caller, Guid.NewGuid()).RecordAllStripeRefundsAsync();

        result.Message.Should().StartWith($"{label}: Stripe refund re_1");
        await _repo.DidNotReceive().AddPaymentAsync(Arg.Any<Payment>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public void Plus_Refusals_AllKept()
    {
        var one = new StripeRefundCheckResult(0, 0m, 0, 0, 0, 0, "A: no.");

        one.Plus(one with { Refusal = "B: no." }).Plus(one with { Refusal = null, SettledCount = 1 }).Message
            .Should().Be("A: no. B: no. 1 pending refund(s) completed.");
    }

    [HumansFact]
    public async Task GetStripeReconciliationAsync_RefundsUnreadable_ListedUnchecked()
    {
        OrderWithRefunds([("re_1", -40m, PaymentStatus.Paid), ("re_2", -5m, PaymentStatus.Pending)], inStripe: null);

        var report = await _service.GetStripeReconciliationAsync();

        report.Rows.Where(r => r.Kind == StripeRowKind.Refund).Select(r => r.Status).Should()
            .Equal(StripeReconciliationStatus.Recorded, StripeReconciliationStatus.Pending);
        report.StripeQueried.Should().BeFalse();
        report.IsReconciled.Should().BeFalse();
    }

    [HumansFact]
    public async Task PaymentsView_UnpaidCheckouts_OnlyInTheirOwnView()
    {
        var order = OrderWithRefunds([("re_1", -40m, PaymentStatus.Paid)], [StripeRefund("re_1", 40m, "succeeded")]);
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>())
            .Returns([Session("cs", order, Charge, 500m, "paid"), Session("cs_gone", order, null, 70m, "unpaid")]);
        var report = await _service.GetStripeReconciliationAsync();

        decimal?[] Amounts(PaymentsView show) => [.. new PaymentsViewModel(report, show).Rows.Select(r => r.AmountEur)];

        Amounts(PaymentsView.All).Should().BeEquivalentTo([500m, -40m]);
        Amounts(PaymentsView.Payments).Should().Equal(500m);
        Amounts(PaymentsView.Refunds).Should().Equal(-40m);
        Amounts(PaymentsView.Unpaid).Should().Equal(70m);
        new PaymentsViewModel(report, PaymentsView.All).PaidIn.Sum(r => r.StripeAmountEur).Should().Be(500m);
    }

    [HumansFact]
    public async Task RecordAllStripeRefundsAsync_StaleRefund_IsSettled()
    {
        var order = OrderWithRefunds([("pyr_1", -40m, PaymentStatus.Pending)], [StripeRefund("pyr_1", 40m, "succeeded")]);
        var stale = (await _repo.GetOrderWithLinesAsync(order))!.Payments.Single(p => p.ExternalRef is "pyr_1");

        var result = await _service.As(Caller, Guid.NewGuid()).RecordAllStripeRefundsAsync();

        result.Should().Be(new StripeRefundCheckResult(0, 0m, 0, 1, 0, 0));
        await _repo.Received(1).UpdatePaymentStatusAsync(stale.Id, PaymentStatus.Paid, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task RecordAllStripeRefundsAsync_RefundsAgree_TouchesNoOrder()
    {
        OrderWithRefunds([("re_1", -40m, PaymentStatus.Paid)], [StripeRefund("re_1", 40m, "succeeded")]);

        var result = await _service.As(Caller, Guid.NewGuid()).RecordAllStripeRefundsAsync();

        result.Should().Be(new StripeRefundCheckResult(0, 0m, 0, 0, 0, 0));
        await _stripe.DidNotReceive().ListStoreRefundsAsync(Charge, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task RecordMissingStripePaymentsAsync_PaidMatchedUnrecorded_OnlyThoseRecorded()
    {
        var missingOrder = Guid.NewGuid();
        var recordedOrder = Guid.NewGuid();
        var teamOrder = Guid.NewGuid();
        var actor = Guid.NewGuid();

        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreCheckoutSessionData>
        {
            Session("cs_missing", missingOrder, "pi_missing", 1800m, "paid"),
            Session("cs_recorded", recordedOrder, "pi_recorded", 100m, "paid"),  // already recorded → skip
            Session("cs_team", teamOrder, "pi_team", 50m, "paid"),               // non-billable → skip
            Session("cs_unpaid", missingOrder, "pi_unpaid", 200m, "unpaid"),     // not paid → skip
        });
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>
        {
            new("pi_recorded", recordedOrder, 100m, Instant.FromUtc(2026, 5, 1, 0, 0), PaymentStatus.Paid),
        });
        _repo.GetOrderByIdAsync(missingOrder, Arg.Any<CancellationToken>()).Returns(CampOrder(missingOrder));
        _repo.GetOrderByIdAsync(teamOrder, Arg.Any<CancellationToken>()).Returns(TeamOrder(teamOrder));

        var result = await _service.As(Caller, actor).RecordMissingStripePaymentsAsync();

        result.RecordedCount.Should().Be(1);
        result.TotalEur.Should().Be(1800m);
        await _repo.Received(1).AddPaymentAsync(
            Arg.Is<Payment>(p =>
                p.OrderId == missingOrder &&
                p.StripePaymentIntentId == "pi_missing" &&
                p.AmountEur == 1800m &&
                p.MethodName == PaymentMethod.Stripe),
            Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().AddPaymentAsync(
            Arg.Is<Payment>(p => p.StripePaymentIntentId == "pi_team" || p.StripePaymentIntentId == "pi_unpaid" || p.StripePaymentIntentId == "pi_recorded"),
            Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(
            StoreAuditActions.StorePaymentsReconciled, "Store", Guid.Empty,
            Arg.Any<string>());
    }

    [HumansFact]
    public async Task RecordMissingStripePaymentsAsync_UnmatchedOrder_IsSkipped()
    {
        var ghostOrder = Guid.NewGuid();
        _stripe.ListStoreCheckoutSessionsAsync(Arg.Any<CancellationToken>()).Returns(new List<StoreCheckoutSessionData>
        {
            Session("cs_ghost", ghostOrder, "pi_ghost", 300m, "paid"),
        });
        _repo.GetRecordedStripePaymentsAsync(Arg.Any<CancellationToken>()).Returns(new List<RecordedStripePayment>());
        _repo.GetOrderByIdAsync(ghostOrder, Arg.Any<CancellationToken>()).Returns((Order?)null); // deleted/unknown

        var result = await _service.As(Caller, Guid.NewGuid()).RecordMissingStripePaymentsAsync();

        result.RecordedCount.Should().Be(0);
        await _repo.DidNotReceive().AddPaymentAsync(Arg.Any<Payment>(), Arg.Any<CancellationToken>());
        await _audit.DidNotReceive().LogAsync(
            StoreAuditActions.StorePaymentsReconciled, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Any<string>());
    }
}
