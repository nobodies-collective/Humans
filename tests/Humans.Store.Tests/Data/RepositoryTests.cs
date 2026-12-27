using AwesomeAssertions;
using Humans.Store.Contracts;
using Humans.Store.Data;
using Humans.Store.Domain;
using NodaTime;

namespace Humans.Store.Tests.Data;

public sealed class RepositoryTests
{
    private readonly Repository _repo;

    public RepositoryTests()
    {
        var options = TestDbOptions.InMemory<StoreDbContext>();
        _repo = new Repository(new TestDbContextFactory<StoreDbContext>(options));
    }

    [HumansFact]
    public async Task AddProductAsync_Product_ReadsBackForEvent()
    {
        var eventId = Guid.NewGuid();
        var product = new Product
        {
            Id = Guid.NewGuid(),
            EventSettingsId = eventId,
            Name = "Tent rental",
            Description = "Rental of a 4-person tent for the event",
            UnitPriceEur = 50m,
            VatRatePercent = 21m,
            DepositAmountEur = 100m,
            OrderableUntil = new LocalDate(2026, 6, 1),
            IsActive = true,
            CreatedAt = Instant.FromUtc(2026, 3, 1, 12, 0),
            UpdatedAt = Instant.FromUtc(2026, 3, 1, 12, 0),
        };

        await _repo.AddProductAsync(product);

        var fetched = await _repo.GetActiveProductsForEventAsync(new StoreEventKey(eventId, 2026));
        fetched.Should().HaveCount(1);
        fetched[0].Id.Should().Be(product.Id);
        fetched[0].Name.Should().Be("Tent rental");
        fetched[0].UnitPriceEur.Should().Be(50m);
        fetched[0].DepositAmountEur.Should().Be(100m);
    }

    [HumansFact]
    public async Task GetRecordedStripeRefundsAsync_Refunds_OnlyThoseCitingStripe()
    {
        var order = new Order { Id = Guid.NewGuid(), CampSeasonId = Guid.NewGuid(), EventSettingsId = Guid.NewGuid() };
        await _repo.AddOrderAsync(order);
        foreach (var (method, reference) in new (PaymentMethod, string)[]
                 {
                     (PaymentMethod.Refund, "re_1"), (PaymentMethod.Refund, "pyr_1"), (PaymentMethod.Refund, "pi_typed"),
                     (PaymentMethod.Refund, "du_1"), (PaymentMethod.Refund, "66f0c1d2e3"), (PaymentMethod.BankTransfer, "re_not_a_refund"),
                 })
            await _repo.AddPaymentAsync(new Payment { Id = Guid.NewGuid(), OrderId = order.Id, AmountEur = -1m, MethodName = method, ExternalRef = reference });

        (await _repo.GetRecordedStripeRefundsAsync()).Select(r => r.Reference).Should().BeEquivalentTo("re_1", "pyr_1", "pi_typed", "du_1");
    }

    [HumansFact]
    public async Task GetActiveProductsForEventAsync_Products_FilteredByEventActive()
    {
        var eventId = Guid.NewGuid();
        var a = MakeProduct(isActive: true, name: "A");
        a.EventSettingsId = eventId;
        var b = MakeProduct(isActive: false, name: "B");
        b.EventSettingsId = eventId;
        var c = MakeProduct(isActive: true, name: "C");
        c.EventSettingsId = Guid.NewGuid();
        await _repo.AddProductAsync(a);
        await _repo.AddProductAsync(b);
        await _repo.AddProductAsync(c);

        var results = await _repo.GetActiveProductsForEventAsync(new StoreEventKey(eventId, 2026));

        results.Should().HaveCount(1);
        results[0].Name.Should().Be("A");
    }

    [HumansFact]
    public async Task ProductsForEvent_OtherEvent_NeverMatches()
    {
        var eventId = Guid.NewGuid();
        var stamped = MakeProduct(isActive: true, name: "Stamped");
        stamped.EventSettingsId = eventId;
        var otherEvent = MakeProduct(isActive: true, name: "Other event");
        otherEvent.EventSettingsId = Guid.NewGuid();
        await _repo.AddProductAsync(stamped);
        await _repo.AddProductAsync(otherEvent);

        (await _repo.GetAllProductsForEventAsync(new StoreEventKey(eventId, 2026)))
            .Select(p => p.Name).Should().Equal("Stamped");
        (await _repo.GetAllProductsForEventAsync(new StoreEventKey(null, 2026))).Should().BeEmpty();
    }

    [HumansFact]
    public async Task AddOrderAsync_Order_ReadsBackWithLines()
    {
        var orderId = Guid.NewGuid();
        var order = new Order
        {
            Id = orderId,
            CampSeasonId = Guid.NewGuid(),
            EventSettingsId = StoreTestEvents.Active.Id,
            CreatedAt = Instant.FromUtc(2026, 3, 1, 12, 0),
            UpdatedAt = Instant.FromUtc(2026, 3, 1, 12, 0),
        };

        await _repo.AddOrderAsync(order);

        var fetched = await _repo.GetOrderWithLinesAsync(orderId);
        fetched.Should().NotBeNull();
        fetched.Id.Should().Be(orderId);
        fetched.Lines.Should().BeEmpty();
        fetched.Payments.Should().BeEmpty();
    }

    [HumansFact]
    public async Task SaveIssuedInvoiceAsync_LegacyOrder_WritesStateName()
    {
        var ct = Xunit.TestContext.Current.CancellationToken;
        var orderId = Guid.NewGuid();
        await _repo.AddOrderAsync(new Order { Id = orderId, CampSeasonId = Guid.NewGuid(), EventSettingsId = StoreTestEvents.Active.Id }, ct);
        var order = await _repo.GetOrderWithLinesAsync(orderId, ct);
        order!.State = OrderState.InvoiceIssued;
        order.StateName = OrderState.InvoiceIssued;

        await _repo.SaveIssuedInvoiceAsync(new Invoice { Id = Guid.NewGuid(), OrderId = orderId }, order, ct);

        var saved = await _repo.GetOrderByIdAsync(orderId, ct);
        saved!.StateName.Should().Be(OrderState.InvoiceIssued);
    }

    [HumansFact]
    public async Task SaveIssuedInvoiceAsync_PaymentSettledMidIssuance_IsKept()
    {
        // The order is read before several slow Holded calls; a Stripe webhook can settle a payment
        // in between. Writing the stale aggregate back would lose the settlement, and there is no
        // concurrency token to catch it.
        var orderId = Guid.NewGuid();
        var lineId = Guid.NewGuid();
        var paymentId = Guid.NewGuid();
        var at = Instant.FromUtc(2026, 3, 1, 12, 0);
        await _repo.AddOrderAsync(new Order
        {
            Id = orderId,
            CampSeasonId = Guid.NewGuid(),
            EventSettingsId = StoreTestEvents.Active.Id,
            State = OrderState.Open,
            CreatedAt = at,
            UpdatedAt = at,
        });
        await _repo.AddLineAsync(new OrderLine
        {
            Id = lineId,
            OrderId = orderId,
            ProductId = Guid.NewGuid(),
            Qty = 2,
            UnitPriceSnapshot = 4m,
            VatRateSnapshot = 21m,
            AddedAt = at,
            AddedByUserId = Guid.NewGuid(),
        });
        await _repo.AddPaymentAsync(new Payment
        {
            Id = paymentId,
            OrderId = orderId,
            AmountEur = 10m,
            MethodName = PaymentMethod.Stripe,
            Status = PaymentStatus.Pending,
            StripePaymentIntentId = "pi_1",
            ReceivedAt = at,
        });

        // Issuance reads the order — with the payment still Pending.
        var stale = await _repo.GetOrderWithLinesAsync(orderId);
        stale.Should().NotBeNull();

        // …and while Holded is being called, the webhook settles it.
        await _repo.UpdatePaymentStatusAsync(paymentId, PaymentStatus.Paid);

        stale.State = OrderState.InvoiceIssued;
        stale.Lines.Single().UnitPriceSnapshot = 5m;
        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            HoldedDocId = "doc-1",
            HoldedDocNumber = "2026-0007",
            IssuedAt = at,
            IssuedByUserId = Guid.NewGuid(),
        };
        stale.IssuedInvoiceId = invoice.Id;
        await _repo.SaveIssuedInvoiceAsync(invoice, stale);

        var reloaded = await _repo.GetOrderWithLinesAsync(orderId);
        reloaded!.Payments.Single().Status.Should().Be(PaymentStatus.Paid);
        // The columns issuance does own still land.
        reloaded.State.Should().Be(OrderState.InvoiceIssued);
        reloaded.IssuedInvoiceId.Should().Be(invoice.Id);
        reloaded.Lines.Single().UnitPriceSnapshot.Should().Be(5m);
    }

    private static Product MakeProduct(bool isActive, string name)
    {
        return new Product
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = "desc",
            UnitPriceEur = 10m,
            VatRatePercent = 21m,
            OrderableUntil = new LocalDate(2026, 12, 31),
            IsActive = isActive,
            CreatedAt = Instant.FromUtc(2026, 1, 1, 0, 0),
            UpdatedAt = Instant.FromUtc(2026, 1, 1, 0, 0),
        };
    }
}
