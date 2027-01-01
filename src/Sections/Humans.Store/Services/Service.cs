using Humans.Base.Extensions;
using Humans.Base.Helpers;
using Humans.Audit.Contracts;
using Humans.Base.Attributes;
using Humans.Camps.Contracts;
using Humans.Permissions.Contracts;
using Humans.Settings.Contracts;
using Humans.Store.Authorization;
using Humans.Store.Contracts;
using Humans.Store.Data;
using Humans.Store.Domain;
using NodaTime.Text;
using Humans.Teams.Contracts;
using Humans.Store.Services.Dtos;
using Humans.Stripe.Contracts;
using NodaTime;
using System.Globalization;
using System.Resources;
using Humans.Base.Threading;

namespace Humans.Store.Services;

internal sealed class Service(
    IStoreRepository repo,
    IAuditLogService audit,
    IAuditViewerService auditViewer,
    ICampService campService,
    ITeamService teamService,
    IPermissionService permissions,
    IClock clock,
    ISettingsService settingsService,
    IStripeService stripeService,
    CatalogService catalogService,
    StoreEvents storeEvents,
    StoreCaller storeCaller,
    ILogger<Service> logger) : IStoreAccountingRead
{
    public async Task<OrderPageData> GetOrderPageDataAsync(
        OrderDto order,
        bool canEdit,
        bool canPayAuthorized,
        CancellationToken ct = default)
    {
        IReadOnlyList<ProductDto> catalog = [];
        if (canEdit)
        {
            catalog = await catalogService.GetActiveCatalogAsync(
                await storeEvents.ForRowAsync(order.EventSettingsId, ct), ct);
        }

        // A pending async payment is excluded from BalanceEur, so without the HasPendingSettlement guard the full
        // balance stays payable a second time while the mandate settles: a double charge.
        return new OrderPageData(
            order,
            catalog,
            canEdit,
            canPayAuthorized && order.BalanceEur > 0 && !order.HasPendingSettlement && order.CounterpartyType == OrderCounterpartyType.Camp,
            stripeService.IsStoreCheckoutConfigured);
    }

    public async Task<MutationResult> CreateOrderAsync(Guid campSeasonId, CancellationToken ct = default)
    {
        var actorUserId = await storeCaller.RequireAsync(
            new OrderAccess(campSeasonId, TeamId: null, State: null), OrderOperationRequirement.Create, ct);
        var season = await campService.GetCampSeasonByIdAsync(campSeasonId, ct);
        if (season is null)
            return RefuseCreation("Store_CampSeasonMissing", "camp season", campSeasonId, actorUserId);

        // No event filter: a CampSeason already is a (camp, event) pair.
        var existing = await repo.GetOrdersForCampSeasonAsync(campSeasonId, ct);
        if (existing.Count > 0)
            return RefuseCreation("Store_CampOrderExists", "camp season", campSeasonId, actorUserId);

        var order = new Order
        {
            CampSeasonId = campSeasonId,
            TeamId = null,
            EventSettingsId = season.EventSettingsId,
        };
        await PrefillBillingAsync(order, season.CampId, ct);
        return await SaveNewOrderAsync(order,
            "Created store order", ct);
    }

    /// <summary>A copy, not a link: each order's invoice needs the details as they stood on it.</summary>
    private async Task PrefillBillingAsync(Order order, Guid campId, CancellationToken ct)
    {
        var camp = await campService.GetCampByIdAsync(campId, ct);
        if (camp is null) return;
        var eventDateBySeason = camp.Seasons.ToDictionary(s => s.Id, s => s.EventGateOpeningDate);
        var previous = (await repo.GetOrdersForCampSeasonsAsync(eventDateBySeason.Keys, ct))
            .OrderByDescending(o => eventDateBySeason[o.CampSeasonId!.Value])
            .ThenByDescending(o => o.CreatedAt)
            .FirstOrDefault();
        if (previous is null) return;

        order.CounterpartyName = previous.CounterpartyName;
        order.CounterpartyVatId = previous.CounterpartyVatId;
        order.CounterpartyAddress = previous.CounterpartyAddress;
        order.CounterpartyCountryCode = previous.CounterpartyCountryCode;
        order.CounterpartyEmail = previous.CounterpartyEmail;
    }

    public async Task<MutationResult> CreateTeamOrderAsync(Guid teamId, CancellationToken ct = default)
    {
        var actorUserId = await storeCaller.RequireAsync(
            new OrderAccess(CampSeasonId: null, teamId, State: null), OrderOperationRequirement.Create, ct);
        var team = await teamService.GetTeamAsync(teamId, ct);
        if (team is null)
            return RefuseCreation("Store_TeamMissing", "team", teamId, actorUserId);
        if (team.ParentTeamId is not null)
            return RefuseCreation("Store_DepartmentOnly", "team", teamId, actorUserId);

        var key = storeEvents.Current();
        if (key.EventSettingsId is not { } eventSettingsId)
            return RefuseCreation("Store_CreateOrderFailed", "team", teamId, actorUserId);

        var existing = await repo.GetOrderForTeamAsync(teamId, key, ct);
        if (existing is not null)
            return RefuseCreation("Store_TeamOrderExists", "team", teamId, actorUserId);

        var order = new Order
        {
            CampSeasonId = null,
            TeamId = teamId,
            EventSettingsId = eventSettingsId,
        };
        return await SaveNewOrderAsync(order,
            $"Created store order for team '{team.Name}' ({key.Year})", ct);
    }

    private async Task<MutationResult> SaveNewOrderAsync(
        Order order, string description, CancellationToken ct)
    {
        var now = clock.GetCurrentInstant();
        order.Id = Guid.NewGuid();
        order.State = OrderState.Open;
        order.StateName = OrderState.Open;
        order.CreatedAt = now;
        order.UpdatedAt = now;
        await repo.AddOrderAsync(order, ct);
        await audit.LogAsync(
            StoreAuditActions.StoreOrderCreated, StoreAuditSubjectTypes.Order, order.Id,
            description);
        return new MutationResult(true, null, order.Id);
    }

    private MutationResult RefuseCreation(string errorKey, string counterpartyType, Guid counterpartyId, Guid actorUserId)
    {
        logger.LogWarning("Store order creation rejected for {CounterpartyType} {CounterpartyId}, actor {ActorUserId}: {ErrorKey}",
            counterpartyType, counterpartyId, actorUserId, errorKey);
        return MutationResult.Failure(errorKey);
    }

    public async Task<MutationResult> AddLineAsync(Guid orderId, Guid productId, int qty, CancellationToken ct = default)
    {
        var actorUserId = storeCaller.RequireUserId();
        if (qty <= 0)
            return RefuseMutation("Store_QuantityPositive", orderId, actorUserId);

        var order = await repo.GetOrderByIdAsync(orderId, ct);
        if (order is null) return RefuseMutation("Store_OrderMissing", orderId, actorUserId);

        if (order.State != OrderState.Open)
            return RefuseMutation("Store_OrderLinesFrozen", orderId, actorUserId);

        var product = await repo.GetProductByIdAsync(productId, ct);
        if (product is null) return RefuseMutation("Store_ProductMissing", orderId, actorUserId);
        await storeCaller.RequireAsync(OrderAccess.Of(order, product.OrderableUntil), OrderOperationRequirement.AddLine, ct);

        if (!product.IsActive)
            return RefuseMutation("Store_ProductInactive", orderId, actorUserId);

        if (product.EventSettingsId != order.EventSettingsId)
            return RefuseMutation("Store_ProductYearMismatch", orderId, actorUserId);

        // A Store admin may edit past OrderableUntil; the audit entry says so.
        var today = clock.TodayIn(settingsService.GetActiveEventSettings()?.TimeZone);
        var deadlinePassed = today > product.OrderableUntil;

        var line = new OrderLine
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            ProductId = product.Id,
            Qty = qty,
            UnitPriceSnapshot = product.UnitPriceEur,
            VatRateSnapshot = product.VatRatePercent,
            DepositAmountSnapshot = product.DepositAmountEur,
            AddedAt = clock.GetCurrentInstant(),
            AddedByUserId = actorUserId,
        };
        await repo.AddLineAsync(line, ct);

        await audit.LogAsync(
            StoreAuditActions.StoreLineAdded, StoreAuditSubjectTypes.OrderLine, line.Id,
            string.Create(CultureInfo.InvariantCulture, $"Added {qty} × '{product.Name}' at {product.UnitPriceEur:0.00} + {product.VatRatePercent:0.##}% VAT")
                + (product.DepositAmountEur is { } deposit ? string.Create(CultureInfo.InvariantCulture, $" + {deposit:0.00} deposit") : string.Empty)
                + (deadlinePassed ? $" (past order deadline {LocalDatePattern.Iso.Format(product.OrderableUntil)})" : string.Empty), order.Id, StoreAuditSubjectTypes.Order);

        return MutationResult.Success;
    }

    public async Task<MutationResult> RemoveLineAsync(Guid orderId, Guid lineId, CancellationToken ct = default)
    {
        var actorUserId = storeCaller.RequireUserId();
        var ctx = await repo.GetLineAsync(lineId, ct);
        if (ctx is null) return RefuseMutation("Store_LineMissing", orderId, actorUserId, lineId);

        if (ctx.OrderId != orderId)
            return RefuseMutation("Store_LineWrongOrder", orderId, actorUserId, lineId);

        await storeCaller.RequireAsync(
            new OrderAccess(ctx.CampSeasonId, ctx.TeamId, ctx.OrderState, ctx.ProductOrderableUntil),
            OrderOperationRequirement.RemoveLine, ct);

        if (ctx.OrderState != OrderState.Open)
            return RefuseMutation("Store_OrderLinesFrozen", orderId, actorUserId, lineId);

        // A Store admin may edit past OrderableUntil; the audit entry says so.
        var today = clock.TodayIn(settingsService.GetActiveEventSettings()?.TimeZone);
        var deadlinePassed = today > ctx.ProductOrderableUntil;

        await repo.RemoveLineAsync(lineId, ct);
        await audit.LogAsync(
            StoreAuditActions.StoreLineRemoved, StoreAuditSubjectTypes.OrderLine, lineId,
            string.Create(CultureInfo.InvariantCulture, $"Removed {ctx.Qty} × '{ctx.ProductName}' (added at {ctx.UnitPriceSnapshot:0.00})")
                + (deadlinePassed ? $" (past order deadline {LocalDatePattern.Iso.Format(ctx.ProductOrderableUntil)})" : string.Empty), ctx.OrderId, StoreAuditSubjectTypes.Order);
        return MutationResult.Success;
    }

    public async Task<MutationResult> UpdateCounterpartyAsync(Guid orderId, OrderCounterpartyInput input, CancellationToken ct = default)
    {
        var actorUserId = storeCaller.RequireUserId();
        var order = await repo.GetOrderByIdAsync(orderId, ct);
        if (order is null) return RefuseMutation("Store_OrderMissing", orderId, actorUserId);
        if (order.TeamId is not null)
            return RefuseMutation("Store_NonBillableText", orderId, actorUserId);
        await storeCaller.RequireAsync(OrderAccess.Of(order), OrderOperationRequirement.EditCounterparty, ct);

        if (input.Name is { Length: > 200 } || input.VatId is { Length: > 50 }
            || input.Address is { Length: > 500 } || input.Email is { Length: > 320 })
            return RefuseMutation("Store_CounterpartyTooLong", orderId, actorUserId);
        var country = Country.Find(input.CountryCode);
        if (country is null && !string.IsNullOrWhiteSpace(input.CountryCode))
            return RefuseMutation("Store_CountryInvalid", orderId, actorUserId);

        order.CounterpartyName = input.Name;
        order.CounterpartyVatId = input.VatId;
        order.CounterpartyAddress = input.Address;
        order.CounterpartyCountryCode = country?.Code;
        order.CounterpartyEmail = input.Email;
        order.UpdatedAt = clock.GetCurrentInstant();

        await repo.UpdateOrderAsync(order, ct);
        await audit.LogAsync(
            StoreAuditActions.StoreCounterpartyEdited, StoreAuditSubjectTypes.Order, orderId,
            "Updated counterparty");
        return MutationResult.Success;
    }

    private MutationResult RefuseMutation(string errorKey, Guid orderId, Guid actorUserId, Guid? lineId = null)
    {
        logger.LogWarning("Store mutation rejected for order {OrderId}, line {LineId}, actor {ActorUserId}: {ErrorKey}",
            orderId, lineId, actorUserId, errorKey);
        return MutationResult.Failure(errorKey);
    }

    public async Task<AdminMutationResult> DeleteOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        var actorUserId = storeCaller.RequireUserId();
        // Checkout creation and webhook recording must finish before deletion checks their retained state.
        using var mutation = await StripePaymentLock.AcquireAsync(logger, ct);
        var order = await repo.GetOrderWithLinesAsync(orderId, ct);
        if (order is null) return RefuseAdminMutation(orderId, actorUserId, "Order not found.");
        await storeCaller.RequireAsync(OrderAccess.Of(order), OrderOperationRequirement.Delete, ct);

        // An issued order is held by a restrictive FK from store_invoices, and a paid one reads zero-balance; without
        // this the delete blows up in EF.
        if (order.State != OrderState.Open)
            return RefuseAdminMutation(orderId, actorUserId,
                "This order has been invoiced; an invoiced order cannot be deleted.");

        // Payments cascade on delete, and any payment row, whatever its status, is a money record that must outlive
        // the order.
        if (order.Payments.Count > 0)
            return RefuseAdminMutation(orderId, actorUserId,
                "This order has payments recorded; an order with payments cannot be deleted.");

        if (order.HasCheckoutAttempt)
            return RefuseAdminMutation(orderId, actorUserId,
                "This order has an unresolved Stripe checkout; wait for its completion or expiry before deleting it.");

        var currentPrices = await LoadCurrentPricesAsync(order, ct);
        var balance = BalanceCalculator.Compute(order, currentPrices).BalanceEur;
        if (balance != 0m)
            return RefuseAdminMutation(orderId, actorUserId,
                string.Create(CultureInfo.InvariantCulture, $"This order has a non-zero balance ({balance:0.00}); only zero-balance orders may be deleted."));

        var counterparty = await ResolveCounterpartyDisplayNameAsync(order, ct);
        await repo.DeleteOrderAsync(orderId, ct);
        await audit.LogAsync(
            StoreAuditActions.StoreOrderDeleted, StoreAuditSubjectTypes.Order, orderId,
            $"Deleted the store order of {counterparty}");
        return AdminMutationResult.Success;
    }

    /// <summary>
    /// A <see cref="PaymentMethod.BankTransfer"/> books money received in the bank, citing the Holded bank movement id
    /// and its value date; a <see cref="PaymentMethod.DepositReturn"/> credits a returned deposit; a
    /// <see cref="PaymentMethod.Refund"/> books money sent back by hand from the Stripe dashboard, stored negative and
    /// citing its reference. Transfers and refunds are uncapped (a camp may have overpaid); deposit returns never
    /// exceed the order's deposits. A <paramref name="valueDate"/> becomes the payment's received date.
    /// </summary>
    public async Task<AdminMutationResult> RecordAdminPaymentAsync(
        Guid orderId,
        PaymentMethod method,
        decimal amountEur,
        string? externalRef,
        string? notes,
        LocalDate? valueDate,
        CancellationToken ct = default,
        Guid? productId = null)
    {
        var actorUserId = storeCaller.RequireUserId();
        if (method is not (PaymentMethod.BankTransfer or PaymentMethod.DepositReturn or PaymentMethod.Refund
            or PaymentMethod.WriteOff))
            return RefuseAdminMutation(orderId, actorUserId,
                $"Only bank transfers, deposit returns, refunds and write-offs can be recorded by hand, not {method}.");
        if (amountEur <= 0)
            return RefuseAdminMutation(orderId, actorUserId, "Amount must be greater than zero.");
        if (amountEur > 9_999_999_999.99m || decimal.Round(amountEur, 2) != amountEur)
            return RefuseAdminMutation(orderId, actorUserId,
                "Amount must be at most 9,999,999,999.99 with no more than two decimal places.");
        if (method == PaymentMethod.Refund && string.IsNullOrWhiteSpace(externalRef))
            return RefuseAdminMutation(orderId, actorUserId, "A refund needs a reference (e.g. the Stripe refund id).");
        if (method == PaymentMethod.BankTransfer && string.IsNullOrWhiteSpace(externalRef))
            return RefuseAdminMutation(orderId, actorUserId, "A bank transfer needs a reference (the Holded bank movement id).");
        if (method == PaymentMethod.BankTransfer && valueDate is null)
            return RefuseAdminMutation(orderId, actorUserId, "A bank transfer needs its value date.");
        if (method == PaymentMethod.WriteOff && string.IsNullOrWhiteSpace(notes))
            return RefuseAdminMutation(orderId, actorUserId, "A write-off needs a reason.");

        var order = await repo.GetOrderWithLinesAsync(orderId, ct);
        if (order is null) return RefuseAdminMutation(orderId, actorUserId, "Order not found.");
        if (order.TeamId is not null)
            return RefuseAdminMutation(orderId, actorUserId, "Team orders are non-billable.");
        await storeCaller.RequireAsync(OrderAccess.Of(order, method: method), OrderOperationRequirement.RecordPayment, ct);

        externalRef = string.IsNullOrWhiteSpace(externalRef) ? null : externalRef.Trim();
        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (externalRef is { Length: > 200 })
            return RefuseAdminMutation(orderId, actorUserId, "Payment reference must be 200 characters or fewer.");
        if (notes is { Length: > 1000 })
            return RefuseAdminMutation(orderId, actorUserId, "Payment notes must be 1000 characters or fewer.");
        if (method == PaymentMethod.DepositReturn && productId is null)
            return RefuseAdminMutation(orderId, actorUserId, "A deposit return needs the product whose deposit it returns.");

        var status = PaymentStatus.Paid;
        // Held to the insert, so the refund check can't book the same refund in between.
        using IDisposable? mutation = method == PaymentMethod.Refund ? await StripePaymentLock.AcquireAsync(logger, ct) : null;
        if (method == PaymentMethod.Refund)
        {
            (status, var refusal) = await CheckRefundReferenceAsync(order, externalRef!, amountEur, ct);
            if (refusal is not null) return RefuseAdminMutation(orderId, actorUserId, refusal);
        }

        var totals = BalanceCalculator.Compute(order, await LoadCurrentPricesAsync(order, ct));
        if (method == PaymentMethod.DepositReturn)
        {
            var lineTotals = totals.Lines.ToDictionary(t => t.LineId);
            var depositTotal = order.Lines.Where(l => l.ProductId == productId).Sum(l => lineTotals[l.Id].DepositEur);
            var returns = order.Payments
                .Where(p => p.MethodName == PaymentMethod.DepositReturn && p.Status == PaymentStatus.Paid)
                .ToList();
            // Returns recorded before they named a product returned every deposit on their order.
            var alreadyReturned = returns.Any(p => p.ProductId is null)
                ? depositTotal
                : returns.Where(p => p.ProductId == productId).Sum(p => p.AmountEur);
            var remaining = depositTotal - alreadyReturned;
            if (amountEur > remaining)
                return RefuseAdminMutation(orderId, actorUserId,
                    string.Create(CultureInfo.InvariantCulture, $"Deposit return of {amountEur:0.00} exceeds the {remaining:0.00} of this product's deposit ")
                    + string.Create(CultureInfo.InvariantCulture, $"still held ({depositTotal:0.00} deposited, {alreadyReturned:0.00} already returned)."));
        }
        if (method == PaymentMethod.WriteOff)
        {
            if (order.State != OrderState.Open)
                return RefuseAdminMutation(orderId, actorUserId,
                    "A write-off goes on the invoice as a discount, so it can only be recorded before invoicing.");
            if (totals.BalanceEur <= 0m)
                return RefuseAdminMutation(orderId, actorUserId, "The camp owes nothing, so there is no shortfall to write off.");
        }

        var signed = method == PaymentMethod.Refund ? -amountEur : amountEur;
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            AmountEur = signed,
            MethodName = method,
            Status = status,
            ExternalRef = externalRef,
            Notes = notes,
            ProductId = method == PaymentMethod.DepositReturn ? productId : null,
            // Midnight UTC falls on the same calendar day in UTC and in the org zone (Europe/Madrid), so the value
            // date reads back unchanged wherever ReceivedAt is shown.
            ReceivedAt = valueDate?.AtMidnight().InUtc().ToInstant() ?? clock.GetCurrentInstant(),
            RecordedByUserId = actorUserId,
        };
        await repo.AddPaymentAsync(payment, ct);
        await audit.LogAsync(
            StoreAuditActions.StorePaymentRecorded, StoreAuditSubjectTypes.Payment, payment.Id,
            (method == PaymentMethod.WriteOff
                ? string.Create(CultureInfo.InvariantCulture, $"Wrote off a shortfall of {signed:0.00}: {notes}")
                : string.Create(CultureInfo.InvariantCulture, $"Recorded {MethodDescription(method)} of {signed:0.00}"))
                + (valueDate is { } d ? $", value date {LocalDatePattern.Iso.Format(d)}" : string.Empty), orderId, StoreAuditSubjectTypes.Order);
        return AdminMutationResult.Success;
    }

    /// <summary>
    /// A refund entered under a Stripe id must be that refund or chargeback: recorded nowhere yet, of this order's
    /// payments, for its amount. Its status is Stripe's. Any other reference is a bank movement, which passes.
    /// </summary>
    private async Task<(PaymentStatus Status, string? Refusal)> CheckRefundReferenceAsync(
        Order order, string reference, decimal amountEur, CancellationToken ct)
    {
        if (reference.StartsWith("pi_", StringComparison.Ordinal))
            return Refuse("That is the id of the payment. Use the refund's own id from Stripe, which starts with re_ or pyr_.");
        var recorded = (await repo.GetRecordedStripeRefundsAsync(ct))
            .FirstOrDefault(r => string.Equals(r.Reference, reference, StringComparison.Ordinal));
        if (recorded is not null)
            return Refuse($"Refund {reference} is already recorded on {(recorded.OrderId == order.Id ? "this" : "another")} order.");
        if (Payment.IsStripeDisputeId(reference))
        {
            if (await stripeService.ListStoreTransactionsAsync(ct) is not { } transactions)
                return Refuse(RefundsUnreadable);
            var intents = PaidIntentsOf(order).ToHashSet(StringComparer.Ordinal);
            var moves = transactions.Where(t => string.Equals(t.SourceId, reference, StringComparison.Ordinal)
                && t.PaymentIntentId is { } pi && intents.Contains(pi)).ToList();
            if (moves.Count == 0)
                return Refuse($"Stripe has no chargeback {reference} on this order's payments.");
            var taken = -moves.Sum(t => t.Amount);
            if (taken <= 0)
                return Refuse($"Stripe gave chargeback {reference} back, so no money was lost.");
            return taken == amountEur
                ? (PaymentStatus.Paid, null)
                : Refuse(string.Create(CultureInfo.InvariantCulture, $"Chargeback {reference} is {taken:0.00} in Stripe, not {amountEur:0.00}."));
        }
        if (!Payment.IsStripeRefundId(reference))
            return (PaymentStatus.Paid, null);

        if (await ListRefundsOfAsync(order, ct) is not { } refunds)
            return Refuse(RefundsUnreadable);
        if (refunds.Find(r => string.Equals(r.RefundId, reference, StringComparison.Ordinal)) is not { } refund)
            return Refuse($"Stripe has no refund {reference} on this order's payments.");
        if (refund.AmountEur != amountEur)
            return Refuse(string.Create(CultureInfo.InvariantCulture, $"Refund {reference} is {refund.AmountEur:0.00} in Stripe, not {amountEur:0.00}."));
        var status = RefundStatusOf(refund.Status);
        return status == PaymentStatus.Failed
            ? Refuse($"Refund {reference} is {refund.Status} in Stripe, so no money was sent back.")
            : (status, null);

        static (PaymentStatus, string?) Refuse(string why) => (PaymentStatus.Failed, why);
    }

    public async Task<AdminMutationResult> DeletePaymentAsync(
        Guid orderId, Guid paymentId, CancellationToken ct = default)
    {
        var actorUserId = storeCaller.RequireUserId();
        var order = await repo.GetOrderWithLinesAsync(orderId, ct);
        if (order is null) return RefuseAdminMutation(orderId, actorUserId, "Order not found.");
        await storeCaller.RequireAsync(OrderAccess.Of(order), OrderOperationRequirement.DeletePayment, ct);
        var payment = order.Payments.FirstOrDefault(p => p.Id == paymentId);
        if (payment is null) return RefuseAdminMutation(orderId, actorUserId, "Payment not found on this order.");

        await repo.DeletePaymentAsync(paymentId, ct);
        await audit.LogAsync(
            StoreAuditActions.StorePaymentDeleted, StoreAuditSubjectTypes.Payment, payment.Id,
            string.Create(CultureInfo.InvariantCulture, $"Deleted {payment.MethodName} payment of {payment.AmountEur:0.00} ({payment.Status}), ")
                + string.Create(CultureInfo.InvariantCulture, $"received {payment.ReceivedAt}, ref {payment.ExternalRef ?? "none"}, PI {payment.StripePaymentIntentId ?? "none"}, ")
                + $"notes {payment.Notes ?? "none"}", orderId, StoreAuditSubjectTypes.Order);
        return AdminMutationResult.Success;
    }

    // Every row has a method name: production had none missing when the int Method column was dropped.
    private static PaymentMethod MethodOf(Payment p) => p.MethodName
        ?? throw new InvalidOperationException($"Payment {p.Id} has no MethodName.");

    private static string MethodDescription(PaymentMethod method) => method switch
    {
        PaymentMethod.BankTransfer => "bank transfer",
        PaymentMethod.DepositReturn => "deposit return",
        PaymentMethod.Refund => "refund",
        _ => method.ToString(),
    };

    private AdminMutationResult RefuseAdminMutation(Guid orderId, Guid actorUserId, string reason)
    {
        logger.LogWarning("Store admin mutation rejected for order {OrderId}, actor {ActorUserId}: {Reason}",
            orderId, actorUserId, reason);
        return AdminMutationResult.Refused(reason);
    }

    private static readonly ResourceManager Resources = new(typeof(StoreResource));

    public async Task<OrderDto?> GetOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        var o = await repo.GetOrderWithLinesAsync(orderId, ct);
        if (o is null) return null;
        var productIds = o.Lines.Select(l => l.ProductId).Distinct().ToList();
        var productNames = await LoadProductNamesAsync(productIds, ct);
        var currentPrices = await LoadCurrentPricesAsync(o, ct);
        return await MapOrderAsync(o, productNames, currentPrices, ct);
    }

    /// <summary>Every counterparty for Store admins and Teams Admins; otherwise the caller's own camps and teams.</summary>
    public async Task<IndexData> GetIndexDataAsync(CancellationToken ct = default)
    {
        var userId = storeCaller.RequireUserId();
        var allCounterparties = await storeCaller.ReadsAllOrdersAsync(userId, ct);
        var key = storeEvents.Current();
        var products = await repo.GetAllProductsForEventAsync(key, ct);
        var activeProducts = products.Where(product => product.IsActive).Select(CatalogService.MapProduct).ToList();
        var currentPrices = ToPrices(products);

        var counterparties = new List<CounterpartyOrders>();

        var campSeasons = (await GetCampsForEventAsync(key, ct))
            .Where(camp => allCounterparties || camp.IsLead(userId))
            .SelectMany(camp => camp.Seasons)
            .ToList();

        HashSet<Guid> orderingFor = allCounterparties
            ? []
            : [.. (await permissions.GetOwnersAsync(StorePermissions.Manage, ct)).Select(o => o.Id)];
        var teams = (await teamService.GetTeamsAsync(ct)).Values
            .Where(t => t.ParentTeamId is null && (allCounterparties || orderingFor.Contains(t.Id)))
            .ToList();
        var campOrders = await repo.GetOrdersForCampSeasonsAsync(
            [.. campSeasons.Select(s => s.Id)], ct);
        var teamOrders = await repo.GetOrdersForTeamsAsync(
            [.. teams.Select(t => t.Id)], key, ct);
        var productIds = campOrders.Concat(teamOrders)
            .SelectMany(o => o.Lines).Select(l => l.ProductId).Distinct().ToList();
        var productNames = await LoadProductNamesAsync(productIds, ct);
        var campOrdersBySeason = campOrders.ToLookup(o => o.CampSeasonId);
        var teamOrdersByTeam = teamOrders.ToLookup(o => o.TeamId);

        foreach (var season in campSeasons)
        {
            // One order per camp-season; for legacy duplicates, surface the highest-balance one and let the admin
            // delete the rest.
            var allOrders = new List<OrderDto>();
            foreach (var order in campOrdersBySeason[season.Id])
                allOrders.Add(await MapOrderAsync(order, productNames, currentPrices, ct, season.Name));
            var primary = allOrders.MaxBy(o => o.BalanceEur);
            IReadOnlyList<OrderDto> orders = primary is null ? [] : [primary];
            counterparties.Add(new CounterpartyOrders(
                OrderCounterpartyType.Camp,
                season.Id,
                season.Name,
                orders));
        }

        foreach (var team in teams)
        {
            var existing = teamOrdersByTeam[team.Id].FirstOrDefault();
            IReadOnlyList<OrderDto> orders = existing is null
                ? []
                : [await MapOrderAsync(existing, productNames, currentPrices, ct, team.Name)];
            counterparties.Add(new CounterpartyOrders(
                OrderCounterpartyType.Team,
                team.Id,
                team.Name,
                orders));
        }

        return new IndexData(
            key.Year,
            activeProducts,
            counterparties)
        {
            EventName = settingsService.GetActiveEventSettings()?.EventName,
            ReadsAllOrders = allCounterparties,
        };
    }

    /// <summary>Camps with a season for the event, each carrying only that season; none before an event exists.</summary>
    private async Task<IReadOnlyList<CampInfo>> GetCampsForEventAsync(StoreEventKey key, CancellationToken ct) =>
        key.EventSettingsId is { } eventId ? await campService.GetCampsForEventAsync(eventId, ct) : [];

    /// <summary>
    /// The fiscal year the transfer screens open on: the active event's, or the current UTC year before one exists.
    /// </summary>
    public int GetCurrentEventYear()
    {
        var activeEvent = settingsService.GetActiveEventSettings();
        return activeEvent?.Year > 0 ? activeEvent.Year : clock.GetCurrentInstant().InUtc().Year;
    }

    /// <summary>Includes deactivated products from the order's event.</summary>
    public async Task<IReadOnlyDictionary<Guid, BalanceCalculator.ProductPrice>> LoadCurrentPricesAsync(
        Order order, CancellationToken ct) =>
        ToPrices(await repo.GetAllProductsForEventAsync(await storeEvents.ForRowAsync(order.EventSettingsId, ct), ct));

    private static IReadOnlyDictionary<Guid, BalanceCalculator.ProductPrice> ToPrices(IEnumerable<Product> products) =>
        products.ToDictionary(
            product => product.Id,
            product => new BalanceCalculator.ProductPrice(
                product.UnitPriceEur, product.VatRatePercent, product.DepositAmountEur));

    private async Task<IReadOnlyDictionary<Guid, string>> LoadProductNamesAsync(
        IReadOnlyCollection<Guid> productIds, CancellationToken ct) =>
        (await repo.GetProductsByIdsAsync(productIds, ct)).ToDictionary(p => p.Id, p => p.Name);

    private async Task<OrderDto> MapOrderAsync(
        Order o,
        IReadOnlyDictionary<Guid, string> productNames,
        IReadOnlyDictionary<Guid, BalanceCalculator.ProductPrice> currentPrices,
        CancellationToken ct,
        string? displayName = null)
    {
        var balance = BalanceCalculator.Compute(o, currentPrices);
        var totalsByLine = balance.Lines.ToDictionary(t => t.LineId);
        var lines = o.Lines.Select(l =>
        {
            var t = totalsByLine[l.Id];
            return new OrderLineDto(
                l.Id, l.ProductId,
                productNames.GetValueOrDefault(l.ProductId, Resources.GetString("Store_UnknownProduct", CultureInfo.CurrentUICulture)!),
                l.Qty, t.EffectiveUnitPrice, t.EffectiveVatRate, t.EffectiveDeposit, t.DepositEur, t.TotalEur);
        }).ToList();

        var payments = o.Payments
            .Select(p => new OrderPaymentDto(
                p.Id, p.AmountEur, MethodOf(p), p.Status, p.StripePaymentIntentId, p.ExternalRef, p.ReceivedAt, p.Notes, p.ProductId))
            .ToList();

        var counterpartyType = o.TeamId is not null
            ? OrderCounterpartyType.Team
            : OrderCounterpartyType.Camp;

        displayName ??= await ResolveCounterpartyDisplayNameAsync(o, ct);

        return new OrderDto(
            o.Id,
            o.CampSeasonId,
            o.TeamId,
            counterpartyType,
            displayName,
            o.EventSettingsId,
            o.State,
            o.CounterpartyName, o.CounterpartyVatId, o.CounterpartyAddress, o.CounterpartyCountryCode, o.CounterpartyEmail,
            o.IssuedInvoiceId,
            lines,
            payments,
            balance.LinesSubtotalEur, balance.VatTotalEur, balance.DepositTotalEur,
            balance.PaymentsTotalEur, balance.BalanceEur,
            o.CreatedAt)
        { HasCheckoutAttempt = o.HasCheckoutAttempt, TotalDueEur = balance.TotalDueEur };
    }

    public async Task<string> ResolveCounterpartyDisplayNameAsync(Order o, CancellationToken ct)
    {
        if (o.TeamId is { } tid)
        {
            var team = await teamService.GetTeamAsync(tid, ct);
            return team?.Name ?? Resources.GetString("Store_UnknownTeam", CultureInfo.CurrentUICulture)!;
        }
        if (o.CampSeasonId is { } sid)
        {
            var season = await campService.GetCampSeasonByIdAsync(sid, ct);
            return season?.Name ?? Resources.GetString("Store_UnknownCamp", CultureInfo.CurrentUICulture)!;
        }
        return Resources.GetString("Store_UnknownCounterparty", CultureInfo.CurrentUICulture)!;
    }

    /// <summary>
    /// What every year-wide view needs to price an order. Shared by the admin summary and the accounting export so their
    /// totals can't drift apart.
    /// </summary>
    private sealed record YearContext(
        IReadOnlyDictionary<Guid, CampSeasonInfo> SeasonsForYear,
        IReadOnlyList<Product> Products,
        IReadOnlyList<Guid> DepartmentIds,
        IReadOnlyDictionary<Guid, string> TeamNames,
        IReadOnlyDictionary<Guid, BalanceCalculator.ProductPrice> CurrentPrices);

    private async Task<YearContext> LoadYearContextAsync(IReadOnlyList<Guid> eventIds, CancellationToken ct)
    {
        var products = await repo.GetAllProductsForEventsAsync(eventIds, ct);
        var seasonsForYear = new Dictionary<Guid, CampSeasonInfo>();
        foreach (var eventId in eventIds)
            foreach (var season in (await campService.GetCampsForEventAsync(eventId, ct)).SelectMany(camp => camp.Seasons))
                seasonsForYear.Add(season.Id, season);
        return await BuildContextAsync(seasonsForYear, products, ct);
    }

    private async Task<YearContext> LoadEventContextAsync(StoreEventKey key, CancellationToken ct)
    {
        var seasons = (await GetCampsForEventAsync(key, ct))
            .SelectMany(camp => camp.Seasons)
            .ToDictionary(season => season.Id);
        return await BuildContextAsync(seasons, await repo.GetAllProductsForEventAsync(key, ct), ct);
    }

    private async Task<YearContext> BuildContextAsync(
        Dictionary<Guid, CampSeasonInfo> seasons, IReadOnlyList<Product> products, CancellationToken ct)
    {
        var allTeams = await teamService.GetTeamsAsync(ct);
        var departmentIds = allTeams.Values
            .Where(t => t.ParentTeamId is null)
            .Select(t => t.Id)
            .ToList();
        var teamNames = allTeams.Values.ToDictionary(t => t.Id, t => t.Name);

        // Reprice Open orders like the order page does, but from the requested event's or year's products: a historical
        // summary must not reprice against a later event's prices.
        var currentPrices = ToPrices(products);

        return new YearContext(seasons, products, departmentIds, teamNames, currentPrices);
    }

    private static Dictionary<Guid, BalanceCalculator.Result> PriceAll(
        IEnumerable<Order> orders, YearContext context) =>
        orders.ToDictionary(o => o.Id, o => BalanceCalculator.Compute(o, context.CurrentPrices));

    /// <summary>For the given event, or the current one when it is null or unknown.</summary>
    public async Task<SummaryDto> GetStoreSummaryAsync(Guid? eventSettingsId, CancellationToken ct = default)
    {
        var (key, eventName) = await storeEvents.SelectAsync(eventSettingsId, ct);
        var context = await LoadEventContextAsync(key, ct);
        var (seasonsForYear, products, departmentIds, teamNames, _) = context;

        var campOrders = seasonsForYear.Count == 0
            ? []
            : await repo.GetOrdersForCampSeasonsAsync(
                [.. seasonsForYear.Keys], ct);

        var campOrdersInYear = campOrders
            .Where(o => o.CampSeasonId is { } sid && seasonsForYear.ContainsKey(sid))
            .ToList();
        var teamOrders = await repo.GetOrdersForTeamsAsync(departmentIds, key, ct);
        var counterparties = campOrdersInYear
            .Select(o => (Order: o, Type: OrderCounterpartyType.Camp,
                Id: o.CampSeasonId!.Value, seasonsForYear[o.CampSeasonId.Value].Name))
            .Concat(teamOrders.Select(o => (Order: o, Type: OrderCounterpartyType.Team,
                Id: o.TeamId!.Value, Name: teamNames.GetValueOrDefault(o.TeamId.Value, "(unknown team)"))))
            .ToList();
        var totalsByOrder = PriceAll(counterparties.Select(c => c.Order), context);
        var bookings = (await repo.GetInvoicesForOrdersAsync(
                [.. campOrdersInYear.Where(o => o.IssuedInvoiceId is not null).Select(o => o.Id)], ct))
            .ToDictionary(i => i.OrderId, i => i.BookingState ?? InvoiceBookingState.NotBooked);
        var productNames = products.ToDictionary(p => p.Id, p => p.Name);

        var byCounterparty = counterparties.Select(c =>
        {
            var totals = totalsByOrder[c.Order.Id];
            var billable = c.Type == OrderCounterpartyType.Camp;
            return new OrderSummaryDto(
                c.Order.Id, c.Type, c.Name, c.Order.State,
                totals.TotalDueEur,
                billable ? totals.PaymentsTotalEur : 0m,
                billable ? totals.BalanceEur : 0m)
            { Booking = bookings.TryGetValue(c.Order.Id, out var booking) ? booking : null };
        }).ToList();

        // By-item aggregates camp AND team orders so suppliers see the full demand.
        var allLineProjections = counterparties
            .SelectMany(c =>
            {
                var lineTotals = totalsByOrder[c.Order.Id].Lines.ToDictionary(t => t.LineId);
                return c.Order.Lines.Select(l => new { l.ProductId, l.Qty, lineTotals[l.Id].TotalEur });
            })
            .ToList();

        var byItem = allLineProjections
            .GroupBy(x => x.ProductId)
            .Select(g => new ProductAggregateDto(
                g.Key,
                productNames.TryGetValue(g.Key, out var n) ? n : "(unknown)",
                g.Sum(x => (long)x.Qty),
                g.Sum(x => x.TotalEur)))
            .ToList();

        var counterpartyRows = counterparties
            .GroupBy(c => (c.Type, c.Id))
            .Select(g =>
            {
                var perProduct = g
                    .SelectMany(c => c.Order.Lines)
                    .GroupBy(l => l.ProductId)
                    .ToDictionary(lg => lg.Key, lg => lg.Sum(l => (long)l.Qty));
                return new CrossTabRow(
                    g.Key.Type, g.First().Name, perProduct);
            }).ToList();
        return new SummaryDto(
            key.Year,
            byCounterparty,
            byItem,
            new CrossTabDto(byItem, counterpartyRows))
        { EventSettingsId = key.EventSettingsId, EventName = eventName };
    }

    /// <summary>
    /// The orders of the year's events. Selected by each order's own event, not through the counterparty: a since-deleted
    /// camp or reparented department still has its money in the books.
    /// </summary>
    private async Task<(IReadOnlyList<Order> Orders, YearContext Context)> LoadYearOrdersForAccountingAsync(
        int year, CancellationToken ct)
    {
        var eventIds = await storeEvents.IdsForYearAsync(year, ct);
        var context = await LoadYearContextAsync(eventIds, ct);
        var orders = await repo.GetOrdersForEventsAsync(eventIds, ct);
        return (orders, context);
    }

    public async Task<IReadOnlyList<AccountingOrderLineDto>> GetOrderLinesAsync(int year, CancellationToken ct = default)
    {
        var (orders, context) = await LoadYearOrdersForAccountingAsync(year, ct);
        var totalsByOrder = PriceAll(orders, context);

        // By id, not event: a line may point at a product deactivated or re-homed since, and the export still needs its name.
        var products = (await repo.GetProductsByIdsAsync(
                [.. orders.SelectMany(o => o.Lines).Select(l => l.ProductId).Distinct()], ct))
            .ToDictionary(p => p.Id);
        var invoiceNumbers = (await repo.GetInvoicesForOrdersAsync(
                [.. orders.Where(o => o.IssuedInvoiceId is not null).Select(o => o.Id)], ct))
            .ToDictionary(i => i.OrderId, i => i.HoldedDocNumber);

        return [.. orders.SelectMany(o =>
        {
            var (counterpartyType, label) = CounterpartyOf(o, context);
            var totalsByLine = totalsByOrder[o.Id].Lines.ToDictionary(t => t.LineId);
            return o.Lines.Select(l =>
            {
                var t = totalsByLine[l.Id];
                products.TryGetValue(l.ProductId, out var product);
                return new AccountingOrderLineDto(
                    year,
                    o.Id,
                    counterpartyType,
                    o.TeamId,
                    label,
                    o.CounterpartyName,
                    o.CounterpartyVatId,
                    o.CounterpartyCountryCode,
                    o.State,
                    invoiceNumbers.GetValueOrDefault(o.Id),
                    l.Id,
                    l.ProductId,
                    product?.Name ?? "(unknown product)",
                    product?.HoldedRevenueAccountNum,
                    product?.HoldedExpenseAccountNum,
                    product?.HoldedTransferAccountNum,
                    l.Qty,
                    t.EffectiveUnitPrice,
                    l.UnitPriceSnapshot,
                    t.EffectiveVatRate,
                    t.TotalEur,
                    t.SubtotalEur,
                    t.VatEur,
                    t.DepositEur,
                    l.AddedAt);
            });
        })];
    }

    public async Task<IReadOnlyList<AccountingPaymentDto>> GetPaymentsAsync(int year, CancellationToken ct = default)
    {
        // Team orders never carry payments; the Paid filter below is what selects.
        var (orders, context) = await LoadYearOrdersForAccountingAsync(year, ct);

        return [.. orders.SelectMany(o =>
        {
            var (counterpartyType, label) = CounterpartyOf(o, context);
            return o.Payments.Where(p => p.Status == PaymentStatus.Paid)
                .Select(p => new AccountingPaymentDto(
                    year,
                    o.Id,
                    counterpartyType,
                    label,
                    p.Id,
                    p.AmountEur,
                    MethodOf(p).ToString(),
                    p.StripePaymentIntentId,
                    p.ExternalRef,
                    p.ReceivedAt));
        })];
    }

    /// <summary>Every order of the year with its counterparty label and totals, selected and priced as the accounting reads are.</summary>
    private async Task<IReadOnlyList<(Order Order, string Label, BalanceCalculator.Result Totals)>> GetPricedOrdersAsync(
        int year, CancellationToken ct)
    {
        var (orders, context) = await LoadYearOrdersForAccountingAsync(year, ct);
        var totalsByOrder = PriceAll(orders, context);
        return [.. orders.Select(o => (o, CounterpartyOf(o, context).Label, totalsByOrder[o.Id]))];
    }

    /// <summary>Every camp order of the year, selected and priced as the accounting reads are, with its counted payments
    /// by method and, while Open, why issuing would refuse it. Asks Holded nothing.</summary>
    internal async Task<IReadOnlyList<CampInvoicing>> GetCampInvoicingAsync(int year, CancellationToken ct = default)
    {
        await storeCaller.RequireReaderAsync(ct);
        var priced = (await GetPricedOrdersAsync(year, ct)).Where(p => p.Order.TeamId is null).ToList();
        var products = (await repo.GetProductsByIdsAsync(
                [.. priced.SelectMany(p => p.Order.Lines).Select(l => l.ProductId).Distinct()], ct))
            .ToDictionary(p => p.Id);
        var invoices = (await repo.GetInvoicesForOrdersAsync(
                [.. priced.Where(p => p.Order.IssuedInvoiceId is not null).Select(p => p.Order.Id)], ct))
            .ToDictionary(i => i.OrderId);
        var threshold = (await repo.GetSettingsAsync(ct)).SimplifiedInvoiceThresholdEur;

        return [.. priced.Select(p =>
        {
            var (order, camp, totals) = p;
            var plan = StoreInvoicePlan.Build(order, totals, InvoiceService.ProductNames(order, products));
            // Counted as the balance counts them, so the split ties to it.
            var counted = order.Payments
                .Where(x => x.Status == PaymentStatus.Paid || (x.Status == PaymentStatus.Pending && x.AmountEur < 0m))
                .ToList();
            decimal Sum(PaymentMethod method) => counted.Where(x => x.MethodName == method).Sum(x => x.AmountEur);
            var invoice = invoices.GetValueOrDefault(order.Id);
            // Split as InvoiceService books them: a card's refunds and disputes go back through the gateway.
            var unbooked = invoice?.BookingState == InvoiceBookingState.Booked ? [] : counted
                .Where(x => x.MethodName is PaymentMethod.Stripe or PaymentMethod.BankTransfer or PaymentMethod.Refund)
                .ToList();
            bool IsCard(Payment x) => x.MethodName == PaymentMethod.Stripe || x.IsStripeRefund || x.IsStripeDispute;
            // NeedsReview means something was posted and something was not.
            decimal? Unbooked(bool card) =>
                unbooked.Where(x => IsCard(x) == card).ToList() is var mine
                && invoice?.BookingState == InvoiceBookingState.NeedsReview && mine.Count > 0
                    ? null
                    : mine.Sum(x => x.AmountEur);
            return new CampInvoicing(
                order.Id, camp, order.State, totals.TotalDueEur,
                Sum(PaymentMethod.Stripe), Sum(PaymentMethod.BankTransfer),
                counted.Where(x => x.MethodName is PaymentMethod.Manual or null).Sum(x => x.AmountEur),
                Sum(PaymentMethod.Refund), Sum(PaymentMethod.DepositReturn), Sum(PaymentMethod.WriteOff),
                plan.KeptDepositsEur, totals.BalanceEur,
                order.State == OrderState.Open ? InvoiceService.GetIssueRefusal(order, plan, products, threshold) : null,
                invoice, order.CreatedAt,
                Unbooked(card: true), Unbooked(card: false));
        })];
    }

    /// <summary><paramref name="Other"/> is Manual plus any payment without a method, so the split always ties to
    /// <paramref name="Balance"/>.</summary>
    internal sealed record CampInvoicing(
        Guid OrderId, string Camp, OrderState State, decimal Total,
        decimal Card, decimal Bank, decimal Other, decimal Refunded, decimal Returned, decimal WrittenOff,
        decimal KeptDeposits, decimal Balance, string? Refusal, Invoice? Invoice, Instant CreatedAt,
        decimal? UnbookedCard, decimal? UnbookedBank);

    async Task<IReadOnlyList<AccountingCampInvoicingDto>> IStoreAccountingRead.GetCampInvoicingAsync(
        int year, CancellationToken ct) =>
        [.. (await GetCampInvoicingAsync(year, ct)).Select(c => new AccountingCampInvoicingDto(
            c.OrderId, IbanFormatter.MaskAllIn(c.Camp), c.State, c.Total, c.Balance,
            c.Refusal is null ? null : IbanFormatter.MaskAllIn(c.Refusal), c.CreatedAt,
            c.UnbookedCard, c.UnbookedBank))];

    /// <summary>Far above any real order's trail; a cap only so a runaway writer can't make the export unbounded.</summary>
    private const int HistoryLimit = 5000;

    /// <summary>
    /// The order page's admin history for every order of the year, one audit read per order and per product: the
    /// audit log is the history and Store keeps no copy.
    /// </summary>
    public async Task<IReadOnlyList<AccountingOrderHistoryDto>> GetOrderHistoryAsync(int year, CancellationToken ct = default)
    {
        await storeCaller.RequireStoreAdminAsync(ct);
        var (orders, context) = await LoadYearOrdersForAccountingAsync(year, ct);
        var orderActions = StoreAuditActions.OrderHistoryForAdmins.Select(a => a.Name).ToList();

        var priceChanges = new Dictionary<Guid, IReadOnlyList<AuditEntry>>();
        foreach (var productId in orders.SelectMany(o => o.Lines).Select(l => l.ProductId).Distinct())
            priceChanges[productId] = await auditViewer.GetFilteredAsync(
                StoreAuditSubjectTypes.Product, productId, userId: null,
                [StoreAuditActions.StoreProductPriceChanged.Name], HistoryLimit, ct: ct);

        var rows = new List<AccountingOrderHistoryDto>();
        foreach (var o in orders)
        {
            var (counterpartyType, label) = CounterpartyOf(o, context);
            var events = (await auditViewer.GetFilteredAsync(
                    subjectType: null, o.Id, userId: null, orderActions, HistoryLimit, includeTargets: true, ct))
                .Concat(o.Lines.Select(l => l.ProductId).Distinct()
                    .SelectMany(id => priceChanges[id])
                    .Where(e => e.OccurredAt >= o.CreatedAt));
            rows.AddRange(events
                .OrderBy(e => e.OccurredAt)
                .Select(e => new AccountingOrderHistoryDto(
                    year, o.Id, counterpartyType, label, e.OccurredAt, e.Action.Name,
                    e.ActorUserId, e.ActorDisplayName, e.Description)));
        }

        await audit.LogAsync(
            StoreAuditActions.StoreOrderHistoryExported, StoreAuditSubjectTypes.Order, Guid.Empty,
            $"Store order history exported for {year}: {rows.Count} entries across {orders.Count} orders");
        return rows;
    }

    private static (OrderCounterpartyType Type, string Label) CounterpartyOf(Order o, YearContext context) =>
        o.TeamId is { } tid
            ? (OrderCounterpartyType.Team, context.TeamNames.GetValueOrDefault(tid, "(unknown team)"))
            : (OrderCounterpartyType.Camp,
                o.CampSeasonId is { } sid && context.SeasonsForYear.TryGetValue(sid, out var season)
                    ? season.Name
                    : "(unknown camp)");

    internal static readonly TrackedLock StripePaymentLock = new("Store.StripePayments");
    internal const decimal MaximumCheckoutAmountEur = 999_999.99m;

    [ExternalWrite]
    public async Task<CheckoutSessionResult> CreateStripeCheckoutSessionAsync(
        OrderDto order,
        decimal amountEur,
        string returnUrl,
        CancellationToken ct = default)
    {
        if (order.CounterpartyType == OrderCounterpartyType.Team)
            return Refuse("Store_NonBillableText");
        if (!stripeService.IsStoreCheckoutConfigured)
            return Refuse("Store_CheckoutUnconfigured");
        if (amountEur <= 0)
            return Refuse("Store_PaymentPositive");
        if (decimal.Round(amountEur, 2) != amountEur)
            return Refuse("Store_PaymentPrecision");
        if (amountEur > MaximumCheckoutAmountEur)
            return Refuse("Store_PaymentAboveCheckoutLimit", MaximumCheckoutAmountEur);

        using var mutation = await StripePaymentLock.AcquireAsync(logger, ct);
        var current = await repo.GetOrderWithLinesAsync(order.Id, ct);
        if (current is null)
            return Refuse("Store_OrderMissing");

        var balance = BalanceCalculator.Compute(current, await LoadCurrentPricesAsync(current, ct)).BalanceEur;
        if (amountEur > balance)
            return Refuse("Store_PaymentAboveBalance", balance);
        if (current.Payments.Any(p => p.Status == PaymentStatus.Pending && p.AmountEur > 0))
            return Refuse("Store_PaymentPending");

        var name = order.CounterpartyName ?? Resources.GetString("Store_CheckoutCampOrder", CultureInfo.CurrentUICulture);
        var description = $"Nobodies Collective - {name}";
        var sessionUrl = await OpenCheckoutSessionAsync(
            current, amountEur, returnUrl, order.CounterpartyEmail, description, ct);
        return sessionUrl is null ? Refuse("Store_PaymentPending") : new CheckoutSessionResult(sessionUrl, null);

        CheckoutSessionResult Refuse(string errorKey, decimal? maximumAmount = null)
        {
            logger.LogWarning("Store checkout rejected for order {OrderId}: {ErrorKey}", order.Id, errorKey);
            return new CheckoutSessionResult(null, errorKey, maximumAmount);
        }
    }

    /// <summary>
    /// Places every transaction on the Store's Stripe account beside what the orders hold. A transaction it has no place
    /// for is reported, never dropped. Checkouts are read only to find the order of an unrecorded payment and to list the
    /// ones nobody paid.
    /// </summary>
    public async Task<StripeReconciliationReport> GetStripeReconciliationAsync(CancellationToken ct = default)
    {
        var all = await stripeService.ListStoreTransactionsAsync(ct);
        var transactions = all?.Where(IsEuro).ToList();
        var sessions = await stripeService.ListStoreCheckoutSessionsAsync(ct);
        var payments = await repo.GetRecordedStripePaymentsAsync(ct);
        var refunds = await repo.GetRecordedStripeRefundsAsync(ct);

        var orders = new Dictionary<Guid, OrderDto>();
        foreach (var id in (sessions ?? []).Select(s => s.OrderId).OfType<Guid>()
                     .Concat(payments.Select(p => p.OrderId)).Concat(refunds.Select(r => r.OrderId)).Distinct())
        {
            if (await GetOrderAsync(id, ct) is { } order) orders[id] = order;
        }

        var paymentRows = PlacePayments(transactions, sessions, payments, orders);
        var listedPayments = paymentRows.Select(r => r.Reference).ToHashSet(StringComparer.Ordinal);
        List<StripeReconciliationRow> rows =
        [
            .. paymentRows,
            .. PlaceMoneyBack(transactions, payments, refunds),
            .. (transactions ?? []).Where(t => !PaymentCategories.Contains(t.ReportingCategory) && !MoneyBackCategories.Contains(t.ReportingCategory))
                .Select(t => new StripeReconciliationRow(
                    StripeRowKind.Other, t.SourceId ?? t.Id, t.Amount, t.Amount, t.CreatedAt, null,
                    StripeOwnCategories.Contains(t.ReportingCategory) ? StripeReconciliationStatus.StripeOnly : StripeReconciliationStatus.Unmatched)
                {
                    Description = string.IsNullOrWhiteSpace(t.Description) ? t.ReportingCategory : t.Description,
                }),
            .. (all ?? []).Where(t => !IsEuro(t)).Select(t => new StripeReconciliationRow(
                StripeRowKind.Other, t.SourceId ?? t.Id, null, 0m, t.CreatedAt, null, StripeReconciliationStatus.Unmatched)
            {
                Description = string.Create(CultureInfo.InvariantCulture, $"{t.Amount:0.00} {t.Currency}, {t.Description ?? t.ReportingCategory}"),
            }),
            .. (sessions ?? []).Where(s => !IsPaid(s) && (s.PaymentIntentId is null || !listedPayments.Contains(s.PaymentIntentId)))
                .Select(s => new StripeReconciliationRow(
                    StripeRowKind.Payment, s.PaymentIntentId, s.AmountEur, 0m, s.CreatedAt, s.OrderId, StripeReconciliationStatus.Unpaid)),
        ];

        return new StripeReconciliationReport(
            stripeService.IsStoreWebhookConfigured,
            CheckoutsQueried: sessions is not null,
            StripeQueried: transactions is not null,
            [.. rows.Select(r => r with { OrderLabel = LabelOf(r.OrderId), StripeOrderLabel = LabelOf(r.StripeOrderId) })]);

        string? LabelOf(Guid? orderId) => orderId is { } id ? orders.GetValueOrDefault(id)?.CounterpartyDisplayName : null;
    }

    // Stripe's reporting categories: https://docs.stripe.com/reports/reporting-categories
    private static readonly HashSet<string> PaymentCategories = new(StringComparer.Ordinal) { "charge", "charge_failure" };

    private static readonly HashSet<string> MoneyBackCategories =
        new(StringComparer.Ordinal) { "refund", "refund_failure", "dispute", "dispute_reversal" };

    /// <summary>Between Stripe and the association: no order ever holds these.</summary>
    private static readonly HashSet<string> StripeOwnCategories = new(StringComparer.Ordinal)
    {
        "fee", "network_cost", "tax", "payout", "payout_reversal", "payout_minimum_balance_hold", "payout_minimum_balance_release",
        "risk_reserved_funds", "topup",
    };

    private static bool IsEuro(StoreTransactionData transaction) =>
        string.Equals(transaction.Currency, "EUR", StringComparison.Ordinal);

    private static bool IsPaid(StoreCheckoutSessionData session) =>
        string.Equals(session.PaymentStatus, "paid", StringComparison.Ordinal);

    private static List<StripeReconciliationRow> PlacePayments(
        IReadOnlyList<StoreTransactionData>? transactions, IReadOnlyList<StoreCheckoutSessionData>? sessions,
        IReadOnlyList<RecordedStripePayment> recorded, Dictionary<Guid, OrderDto> orders)
    {
        var recordedByPi = recorded.ToDictionary(p => p.PaymentIntentId, StringComparer.Ordinal);
        var sessionByPi = (sessions ?? []).Where(s => s.PaymentIntentId is not null)
            .GroupBy(s => s.PaymentIntentId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var rows = (transactions ?? []).Where(t => PaymentCategories.Contains(t.ReportingCategory))
            .GroupBy(t => t.PaymentIntentId ?? t.SourceId ?? t.Id, StringComparer.Ordinal)
            .Select(g =>
            {
                var here = recordedByPi.GetValueOrDefault(g.Key);
                var session = sessionByPi.GetValueOrDefault(g.Key);
                var orderId = here?.OrderId ?? session?.OrderId;
                var charged = g.Where(t => t.Amount > 0).Sum(t => t.Amount);
                var net = g.Sum(t => t.Amount);
                // A bank debit is on Stripe's list from the day it is asked for; only the checkout says it was paid.
                var isSettled = session is not null ? IsPaid(session) : sessions is not null || here?.Status != PaymentStatus.Pending;
                var inStripe = net <= 0 ? PaymentStatus.Failed : isSettled ? PaymentStatus.Paid : PaymentStatus.Pending;
                var status = here is null && inStripe == PaymentStatus.Pending
                    ? StripeReconciliationStatus.Pending
                    : Classify(here?.Status, inStripe, IsBillable(orderId), isSameOrder: true, here?.AmountEur == charged);
                return new StripeReconciliationRow(
                    StripeRowKind.Payment, g.Key, here?.AmountEur ?? charged, net, g.Min(t => t.CreatedAt), orderId, status)
                {
                    Description = g.First().Description,
                };
            }).ToList();

        var inLedger = rows.Select(r => r.Reference).ToHashSet(StringComparer.Ordinal);
        rows.AddRange(recorded.Where(p => !inLedger.Contains(p.PaymentIntentId)).Select(p =>
        {
            var isMissing = transactions is not null && p.Status == PaymentStatus.Paid;
            var paid = !isMissing && sessionByPi.TryGetValue(p.PaymentIntentId, out var s) && IsPaid(s) ? s : null;
            return new StripeReconciliationRow(
                StripeRowKind.Payment, p.PaymentIntentId, p.AmountEur, paid?.AmountEur ?? 0m, p.ReceivedAt, p.OrderId,
                isMissing ? StripeReconciliationStatus.NotInStripe
                    : paid is not null
                        ? Classify(p.Status, PaymentStatus.Paid, isOrderKnown: true, isSameOrder: true, p.AmountEur == paid.AmountEur)
                        : Unchecked(p.Status));
        }));

        // A paid checkout still tells of a missing payment when the transactions can't be read or don't show it yet.
        var listed = rows.Select(r => r.Reference).ToHashSet(StringComparer.Ordinal);
        rows.AddRange(sessionByPi.Values.Where(s => IsPaid(s) && !listed.Contains(s.PaymentIntentId)).Select(s => new StripeReconciliationRow(
            StripeRowKind.Payment, s.PaymentIntentId, s.AmountEur, 0m, s.CreatedAt, s.OrderId,
            Classify(null, PaymentStatus.Paid, IsBillable(s.OrderId), isSameOrder: true, isSameAmount: true))));
        return rows;

        bool IsBillable(Guid? orderId) => orderId is { } id && orders.TryGetValue(id, out var order)
            && order.CounterpartyType != OrderCounterpartyType.Team;
    }

    /// <summary>Refunds and chargebacks. One recorded twice is placed once, on the order it belongs to if it is there.</summary>
    private static List<StripeReconciliationRow> PlaceMoneyBack(
        IReadOnlyList<StoreTransactionData>? transactions, IReadOnlyList<RecordedStripePayment> payments,
        IReadOnlyList<RecordedStripeRefund> recorded)
    {
        var paymentByPi = payments.ToDictionary(p => p.PaymentIntentId, StringComparer.Ordinal);
        var recordedById = recorded.ToLookup(r => r.Reference, StringComparer.Ordinal);

        var rows = new List<StripeReconciliationRow>();
        foreach (var g in (transactions ?? []).Where(t => MoneyBackCategories.Contains(t.ReportingCategory))
                     .GroupBy(t => t.SourceId ?? t.Id, StringComparer.Ordinal))
        {
            var first = g.MinBy(t => t.CreatedAt)!;
            var kind = first.ReportingCategory.StartsWith("refund", StringComparison.Ordinal) ? StripeRowKind.Refund : StripeRowKind.Chargeback;
            var sent = g.Where(t => t.Amount < 0).Sum(t => t.Amount);
            var net = g.Sum(t => t.Amount);
            var inStripe = net >= 0 ? PaymentStatus.Failed
                : first.RefundStatus is { } said ? RefundStatusOf(said) : PaymentStatus.Paid;
            var payment = first.PaymentIntentId is { } pi ? paymentByPi.GetValueOrDefault(pi) : null;
            StripeReconciliationRow Row(RecordedStripeRefund? here, decimal moved, StripeReconciliationStatus status) => new(
                kind, g.Key, here?.AmountEur ?? sent, moved, first.CreatedAt, here?.OrderId ?? payment?.OrderId, status)
            {
                StripeOrderId = payment?.OrderId,
            };

            var copies = recordedById[g.Key].OrderBy(r => r.OrderId != payment?.OrderId).ThenBy(r => r.ReceivedAt).ToList();
            var owner = copies.FirstOrDefault();
            rows.Add(Row(owner, inStripe == PaymentStatus.Failed ? 0m : net, Classify(
                // The refund check reads refunds of paid payments only.
                owner?.Status, inStripe, payment?.Status == PaymentStatus.Paid,
                isSameOrder: payment is null || owner?.OrderId == payment.OrderId, owner?.AmountEur == sent)));
            rows.AddRange(copies.Skip(1).Select(copy => Row(copy, 0m, StripeReconciliationStatus.Duplicate)));
        }

        var inLedger = rows.Select(r => r.Reference).ToHashSet(StringComparer.Ordinal);
        rows.AddRange(recorded.Where(r => !inLedger.Contains(r.Reference)).Select(r => new StripeReconciliationRow(
            r.Reference.StartsWith('d') ? StripeRowKind.Chargeback : StripeRowKind.Refund, r.Reference, r.AmountEur, 0m, r.ReceivedAt, r.OrderId,
            transactions is null || r.Status == PaymentStatus.Failed ? Unchecked(r.Status) : StripeReconciliationStatus.NotInStripe)));
        return rows;
    }

    /// <summary>What Humans holds, when there is nothing in Stripe to hold it against.</summary>
    private static StripeReconciliationStatus Unchecked(PaymentStatus here) => here switch
    {
        PaymentStatus.Paid => StripeReconciliationStatus.Recorded,
        PaymentStatus.Pending => StripeReconciliationStatus.Pending,
        _ => StripeReconciliationStatus.Failed,
    };

    private static StripeReconciliationStatus Classify(
        PaymentStatus? here, PaymentStatus inStripe, bool isOrderKnown, bool isSameOrder, bool isSameAmount) => (here, inStripe) switch
        {
            (null or PaymentStatus.Failed, PaymentStatus.Failed) => StripeReconciliationStatus.Failed,
            (null, _) => isOrderKnown ? StripeReconciliationStatus.Missing : StripeReconciliationStatus.Unmatched,
            _ when !isSameOrder => StripeReconciliationStatus.Mismatch,
            (_, PaymentStatus.Failed) => StripeReconciliationStatus.FailedInStripe,
            (PaymentStatus.Failed, _) => StripeReconciliationStatus.RecordedFailed,
            _ when !isSameAmount => StripeReconciliationStatus.Mismatch,
            // Whatever Humans holds: a refund entered by hand can be Paid from the start.
            (_, PaymentStatus.Pending) => StripeReconciliationStatus.Pending,
            (PaymentStatus.Pending, _) => StripeReconciliationStatus.SettledInStripe,
            _ => StripeReconciliationStatus.Recorded,
        };

    public async Task<StripeReconciliationResult> RecordMissingStripePaymentsAsync(CancellationToken ct = default)
    {
        await storeCaller.RequireStoreAdminAsync(ct);
        var sessions = await stripeService.ListStoreCheckoutSessionsAsync(ct) ?? [];
        var recorded = await repo.GetRecordedStripePaymentsAsync(ct);
        var recordedPis = recorded.Select(p => p.PaymentIntentId).ToHashSet(StringComparer.Ordinal);

        var count = 0;
        var total = 0m;
        foreach (var s in sessions)
        {
            if (!string.Equals(s.PaymentStatus, "paid", StringComparison.Ordinal)) continue;
            if (s.OrderId is not { } orderId || s.PaymentIntentId is not { } pi || s.AmountEur is not { } amount) continue;
            if (amount <= 0 || recordedPis.Contains(pi)) continue;

            // Never fabricate a payment on an unmatched or non-billable (Team) order.
            var order = await repo.GetOrderByIdAsync(orderId, ct);
            if (order is null || order.TeamId is not null) continue;

            using (await StripePaymentLock.AcquireAsync(logger, ct))
            {
                await RecordStripePaymentCoreAsync(orderId, pi, amount, PaymentStatus.Paid, ct); // idempotent on PI id
                // Stands in for the undelivered completed webhook, so it releases the attempt the same way.
                await ClearCheckoutAttemptAsync(s, ct);
            }
            count++;
            total += amount;
        }

        if (count > 0)
        {
            await audit.LogAsync(
                StoreAuditActions.StorePaymentsReconciled, StoreAuditSubjectTypes.Store, Guid.Empty,
                string.Create(CultureInfo.InvariantCulture, $"Reconciled {count} Stripe payment(s) totalling {total:0.00} from the Store Stripe account"));
        }

        return new StripeReconciliationResult(count, total);
    }

    /// <summary>
    /// Books every Stripe refund on the order's paid Stripe payments that no <see cref="PaymentMethod.Refund"/> row cites
    /// yet, as a negative refund carrying the Stripe refund id: <see cref="PaymentStatus.Pending"/> while Stripe is still
    /// sending it, so the amount owed drops at once, and moves booked ones to Paid or Failed as Stripe settles them. Read only on the Stripe side: the refund itself
    /// is issued by a person on the Stripe dashboard. Running it again books nothing new.
    /// </summary>
    public async Task<StripeRefundCheckResult> RecordStripeRefundsAsync(
        Guid orderId, CancellationToken ct = default)
    {
        var actorUserId = storeCaller.RequireUserId();
        var order = await repo.GetOrderWithLinesAsync(orderId, ct);
        if (order is null) return RefuseRefundCheck(orderId, "Order not found.");
        if (order.TeamId is not null) return RefuseRefundCheck(orderId, "Team orders are non-billable.");
        await storeCaller.RequireAsync(OrderAccess.Of(order), OrderOperationRequirement.RecordFinancePayment, ct);

        if (!PaidIntentsOf(order).Any())
            return RefuseRefundCheck(orderId, "No paid Stripe payments to check.");
        if (await ListRefundsOfAsync(order, ct) is not { } refunds)
            return RefuseRefundCheck(orderId, RefundsUnreadable);

        using var mutation = await StripePaymentLock.AcquireAsync(logger, ct);
        // Reread under the lock so a concurrent check can't book the same refund twice.
        order = await repo.GetOrderWithLinesAsync(orderId, ct);
        if (order is null) return RefuseRefundCheck(orderId, "Order not found.");
        var booked = order.Payments
            .Where(p => p.MethodName == PaymentMethod.Refund && p.ExternalRef is not null)
            .GroupBy(p => p.ExternalRef!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var listedIds = refunds.Select(r => r.RefundId).ToHashSet(StringComparer.Ordinal);
        var unknown = order.Payments
            .Where(p => p.MethodName == PaymentMethod.Refund && p.Status != PaymentStatus.Failed && !p.IsStripeDispute
                && (p.ExternalRef is null || !listedIds.Contains(p.ExternalRef)))
            .ToList();
        var onOtherOrders = (await repo.GetRecordedStripeRefundsAsync(ct))
            .Where(r => r.OrderId != orderId).Select(r => r.Reference).ToHashSet(StringComparer.Ordinal);

        var recorded = 0;
        var total = 0m;
        var pending = 0;
        var settled = 0;
        var failed = 0;
        var canceled = 0;
        var doubts = new List<string>();
        foreach (var refund in refunds.OrderBy(r => r.CreatedAt))
        {
            var status = RefundStatusOf(refund.Status);
            if (booked.TryGetValue(refund.RefundId, out var existing))
            {
                // Only forward moves: Pending → Paid/Failed, or a refund Stripe later reverses → Failed.
                if (existing.Status == status || existing.Status == PaymentStatus.Failed
                    || (existing.Status == PaymentStatus.Paid && status == PaymentStatus.Pending))
                    continue;
                await MoveRefundAsync(existing, orderId, status, refund.Status, ct);
                if (status == PaymentStatus.Paid) settled++;
                else if (string.Equals(refund.Status, "canceled", StringComparison.Ordinal)) canceled++;
                else failed++;
                continue;
            }

            // A refund that never went through moves no money; nothing to book.
            if (status == PaymentStatus.Failed) continue;

            // Entered by hand on the wrong order or under another reference: booking it here would count it twice.
            if (onOtherOrders.Contains(refund.RefundId))
            {
                doubts.Add($"Stripe refund {refund.RefundId} is already recorded on another order, so it was not recorded here.");
                continue;
            }
            if (unknown.Find(p => p.CitesStripe || p.AmountEur == -refund.AmountEur) is { } twin)
            {
                doubts.Add(string.Create(CultureInfo.InvariantCulture,
                    $"Stripe refund {refund.RefundId} of {refund.AmountEur:0.00} was not recorded: it may already be on the order as the refund with reference {twin.ExternalRef ?? "(none)"}. ")
                    + "If it is, have an Admin delete that entry and check again; if not, record Stripe's by hand under its id.");
                continue;
            }

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                OrderId = orderId,
                AmountEur = -refund.AmountEur,
                MethodName = PaymentMethod.Refund,
                Status = status,
                ExternalRef = refund.RefundId,
                Notes = $"Stripe refund of {refund.PaymentIntentId}",
                ReceivedAt = refund.CreatedAt,
                RecordedByUserId = actorUserId,
            };
            await repo.AddPaymentAsync(payment, ct);
            await audit.LogAsync(
                StoreAuditActions.StorePaymentRecorded, StoreAuditSubjectTypes.Payment, payment.Id,
                string.Create(CultureInfo.InvariantCulture, $"Recorded {(status == PaymentStatus.Pending ? "pending " : "")}Stripe refund of {payment.AmountEur:0.00}"), orderId, StoreAuditSubjectTypes.Order);
            recorded++;
            total += refund.AmountEur;
            if (status == PaymentStatus.Pending) pending++;
        }

        if (doubts.Count > 0)
            logger.LogWarning("Stripe refund check left refunds of order {OrderId} unrecorded: {Doubts}", orderId, doubts);
        return new StripeRefundCheckResult(recorded, total, pending, settled, failed, canceled,
            doubts.Count == 0 ? null : string.Join(' ', doubts));
    }

    private async Task MoveRefundAsync(Payment refund, Guid orderId, PaymentStatus status, string inStripe, CancellationToken ct)
    {
        await repo.UpdatePaymentStatusAsync(refund.Id, status, ct);
        var (action, verb) = status == PaymentStatus.Paid
            ? (StoreAuditActions.StorePaymentSettled, "completed")
            : (StoreAuditActions.StorePaymentFailed, $"{inStripe} in Stripe, no longer counted");
        await audit.LogAsync(action, StoreAuditSubjectTypes.Payment, refund.Id,
            string.Create(CultureInfo.InvariantCulture, $"Stripe refund of {refund.AmountEur:0.00} {verb}"), orderId, StoreAuditSubjectTypes.Order);
    }

    private static IEnumerable<string> PaidIntentsOf(Order order) => order.Payments
        .Where(p => p.MethodName == PaymentMethod.Stripe && p.Status == PaymentStatus.Paid)
        .Select(p => p.StripePaymentIntentId).OfType<string>();

    /// <summary>What Stripe sent back on the order's paid payments; null when it could not be read.</summary>
    private async Task<List<StoreRefundData>?> ListRefundsOfAsync(Order order, CancellationToken ct)
    {
        var refunds = new List<StoreRefundData>();
        foreach (var pi in PaidIntentsOf(order))
        {
            if (await stripeService.ListStoreRefundsAsync(pi, ct) is not { } listed)
                return null;
            refunds.AddRange(listed);
        }
        return refunds;
    }

    private const string RefundsUnreadable =
        "Couldn't read refunds from Stripe with the Store account's read key. The Stripe warning in the log says why.";

    /// <summary>Runs <see cref="RecordStripeRefundsAsync"/> on every order whose refunds differ from Stripe's.</summary>
    public async Task<StripeRefundCheckResult> RecordAllStripeRefundsAsync(CancellationToken ct = default)
    {
        var report = await GetStripeReconciliationAsync(ct);
        var total = new StripeRefundCheckResult(0, 0m, 0, 0, 0, 0);
        if (!report.StripeQueried)
            return total with { Refusal = RefundsUnreadable };

        foreach (var row in report.Rows.Where(r => r.NeedsRefundCheck).DistinctBy(r => r.OrderId))
        {
            var result = await RecordStripeRefundsAsync(row.OrderId!.Value, ct);
            total = total.Plus(result.Refusal is null ? result : result with { Refusal = $"{row.OrderLabel}: {result.Refusal}" });
        }
        return total;
    }

    /// <summary>
    /// The daily check: moves booked refunds to Paid or Failed once Stripe has, and returns what then still differs.
    /// It records nothing new; that stays with a person.
    /// </summary>
    public async Task<StripeReconciliationReport> SettleStripeRefundsAsync(CancellationToken ct = default)
    {
        var report = await GetStripeReconciliationAsync(ct);
        var stale = report.Rows.Where(r => r.NeedsRefundCheck && r.Status != StripeReconciliationStatus.Missing).ToList();
        if (stale.Count == 0) return report;

        using (await StripePaymentLock.AcquireAsync(logger, ct))
        {
            foreach (var row in stale)
            {
                var status = row.Status == StripeReconciliationStatus.SettledInStripe ? PaymentStatus.Paid : PaymentStatus.Failed;
                var orderId = row.OrderId!.Value;
                var refund = (await repo.GetOrderWithLinesAsync(orderId, ct))?.Payments.FirstOrDefault(p =>
                    p.MethodName == PaymentMethod.Refund && string.Equals(p.ExternalRef, row.Reference, StringComparison.Ordinal));
                // A person may have run the check or deleted it since the report was read.
                if (refund is null || refund.Status == status || refund.Status == PaymentStatus.Failed) continue;
                await MoveRefundAsync(refund, orderId, status, "failed", ct);
                // Once Failed on both sides it leaves the review list, but the camp still waits for its money.
                if (status == PaymentStatus.Failed)
                    logger.LogError("Stripe refund {Reference} of order {OrderId} failed: the camp did not get its money back", row.Reference, orderId);
            }
        }
        return await GetStripeReconciliationAsync(ct);
    }

    /// <summary>Stripe's <c>pending</c> and <c>requires_action</c> are money on its way out; <c>failed</c> and
    /// <c>canceled</c> are money that never left or came back.</summary>
    private static PaymentStatus RefundStatusOf(string stripeStatus) => stripeStatus switch
    {
        "succeeded" => PaymentStatus.Paid,
        "failed" or "canceled" => PaymentStatus.Failed,
        _ => PaymentStatus.Pending,
    };

    public string DashboardUrl(string paymentIntentId) => stripeService.StorePaymentDashboardUrl(paymentIntentId);

    private StripeRefundCheckResult RefuseRefundCheck(Guid orderId, string reason)
    {
        logger.LogWarning("Stripe refund check refused for order {OrderId}: {Reason}", orderId, reason);
        return new StripeRefundCheckResult(0, 0m, 0, 0, 0, 0, reason);
    }

    /// <summary>
    /// One payable session per order: an unchanged amount replays the open attempt's session through its idempotency key;
    /// a changed amount expires that session and opens a new attempt. Null when the superseded session had already been
    /// paid, so no replacement exists.
    /// </summary>
    private async Task<string?> OpenCheckoutSessionAsync(
        Order order, decimal amountEur, string returnUrl, string? customerEmail, string description, CancellationToken ct)
    {
        var orderId = order.Id;

        var session = order is { CheckoutAttemptId: { } openAttempt } && order.CheckoutAmountEur == amountEur
            ? await TryReplayAsync(openAttempt)
            : null;
        if (IsComplete(session))
            return null;

        var attemptId = order.CheckoutAttemptId;
        if (session is not { Status: "open", Url: not null })
        {
            attemptId = Guid.NewGuid();
            session = await stripeService.CreateCheckoutSessionAsync(
                orderId, amountEur, returnUrl, returnUrl, customerEmail, description, ct,
                checkoutAttemptId: attemptId, supersededSessionId: order.CheckoutSessionId);
            if (IsComplete(session) || session.Url is null)
                return null;
        }

        if (attemptId != order.CheckoutAttemptId
            || !string.Equals(order.CheckoutSessionId, session.SessionId, StringComparison.Ordinal))
        {
            await WriteCheckoutAttemptAsync(orderId, attemptId, session.SessionId, amountEur, ct);
        }
        return session.Url;

        bool IsComplete(StoreCheckoutSessionData? s)
        {
            if (!string.Equals(s?.Status, "complete", StringComparison.Ordinal)) return false;
            logger.LogWarning("Checkout session {SessionId} for order {OrderId} already completed; no new session opened.",
                s!.SessionId, orderId);
            return true;
        }

        async Task<StoreCheckoutSessionData?> TryReplayAsync(Guid replayAttemptId)
        {
            try
            {
                return await stripeService.CreateCheckoutSessionAsync(
                    orderId, amountEur, returnUrl, returnUrl, customerEmail, description, ct,
                    checkoutAttemptId: replayAttemptId);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Stripe rejects a replay whose other arguments changed (a counterparty edit). Replacing the attempt
                // expires its session first, so falling through never leaves two payable.
                logger.LogWarning(ex, "Replaying checkout attempt {AttemptId} for order {OrderId} failed; replacing it.",
                    replayAttemptId, orderId);
                return null;
            }
        }
    }

    // Called only while the ingestion lock is held, including from webhook state transitions.
    private async Task RecordStripePaymentCoreAsync(
        Guid orderId, string paymentIntentId, decimal amountEur, PaymentStatus status, CancellationToken ct)
    {
        if (amountEur <= 0)
            throw new ArgumentOutOfRangeException(nameof(amountEur), "Stripe payment amount must be positive.");
        if (string.IsNullOrWhiteSpace(paymentIntentId))
            throw new ArgumentException("PaymentIntent id is required.", nameof(paymentIntentId));

        if (await repo.StripePaymentIntentExistsAsync(paymentIntentId, ct))
            return; // duplicate Stripe webhook delivery

        // Defense in depth: never record a payment on a team-owned order.
        var order = await repo.GetOrderByIdAsync(orderId, ct);
        if (order is not null && order.TeamId is not null)
            throw new InvalidOperationException("Team orders are non-billable.");

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            AmountEur = amountEur,
            MethodName = PaymentMethod.Stripe,
            Status = status,
            StripePaymentIntentId = paymentIntentId,
            ReceivedAt = clock.GetCurrentInstant(),
            RecordedByUserId = null,
        };
        await repo.AddPaymentAsync(payment, ct);
        var settlement = status switch
        {
            PaymentStatus.Pending => "Pending Stripe payment (mandate captured, not yet cleared)",
            PaymentStatus.Failed => "Failed Stripe payment (settlement rejected)",
            _ => "Recorded Stripe payment",
        };
        await audit.LogAsync(
            StoreAuditActions.StorePaymentRecorded, StoreAuditSubjectTypes.Payment, payment.Id,
            string.Create(CultureInfo.InvariantCulture, $"{settlement} of {amountEur:0.00}"),
            "StripeWebhook",
            orderId, StoreAuditSubjectTypes.Order);
    }

    public async Task HandleStripeCheckoutWebhookEventAsync(StoreCheckoutWebhookEvent evt, CancellationToken ct = default)
    {
        using var mutation = await StripePaymentLock.AcquireAsync(logger, ct);
        switch (evt.Kind)
        {
            case StoreCheckoutEventKind.CheckoutSessionCompleted:
                await HandleCheckoutSessionCompletedAsync(evt, ct);
                await ClearCheckoutAttemptAsync(evt.Session, ct);
                break;

            case StoreCheckoutEventKind.CheckoutSessionAsyncPaymentSucceeded:
                await TransitionAsyncPaymentAsync(evt, PaymentStatus.Paid, ct);
                break;

            case StoreCheckoutEventKind.CheckoutSessionAsyncPaymentFailed:
                await TransitionAsyncPaymentAsync(evt, PaymentStatus.Failed, ct);
                break;

            case StoreCheckoutEventKind.CheckoutSessionExpired:
                await HandleCheckoutSessionExpiredAsync(evt, ct);
                await ClearCheckoutAttemptAsync(evt.Session, ct);
                break;

            default:
                logger.LogDebug("Ignoring Stripe webhook event {EventId} of unhandled kind {Kind}", evt.EventId, evt.Kind);
                break;
        }
    }

    private async Task HandleCheckoutSessionCompletedAsync(StoreCheckoutWebhookEvent evt, CancellationToken ct)
    {
        if (evt.Session is not { } session)
        {
            logger.LogWarning("checkout.session.completed event {EventId} did not contain a Session payload", evt.EventId);
            return;
        }

        if (session.OrderId is not { } orderId)
        {
            logger.LogWarning(
                "Stripe Checkout Session {SessionId} has no humans_store_order_id metadata; skipping.",
                session.SessionId);
            return;
        }

        if (session.PaymentIntentId is not { } paymentIntentId)
        {
            logger.LogWarning(
                "Stripe Checkout Session {SessionId} has no PaymentIntentId; skipping.",
                session.SessionId);
            return;
        }

        if (session.AmountEur is not { } amountEur || amountEur <= 0)
        {
            logger.LogWarning(
                "Stripe Checkout Session {SessionId} has non-positive AmountTotal; skipping.",
                session.SessionId);
            return;
        }

        // "paid" is a settled sync payment; "unpaid" is an async method with only the debit mandate captured. A mandate
        // isn't money: record it Pending so the balance ignores it until async_payment_succeeded.
        var status = string.Equals(session.PaymentStatus, "paid", StringComparison.Ordinal)
            ? PaymentStatus.Paid
            : PaymentStatus.Pending;

        try
        {
            await RecordStripePaymentCoreAsync(orderId, paymentIntentId, amountEur, status, ct);
            logger.LogInformation(
                "Recorded Stripe payment ({Status}) for order {OrderId} (session {SessionId}, PI {PaymentIntentId}, EUR {Amount})",
                status, orderId, session.SessionId, paymentIntentId, amountEur);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to record Stripe payment for order {OrderId} (session {SessionId})",
                orderId, session.SessionId);
            // A failed recording must not become a successful webhook acknowledgement.
            throw;
        }
    }

    /// <summary>Only the order's current attempt is cleared; a superseded session's event leaves its replacement open.</summary>
    private async Task ClearCheckoutAttemptAsync(StoreCheckoutSessionData? session, CancellationToken ct)
    {
        if (session is not { OrderId: { } orderId }) return;
        var order = await repo.GetOrderByIdAsync(orderId, ct);
        if (order is null || !string.Equals(order.CheckoutSessionId, session.SessionId, StringComparison.Ordinal))
            return;

        await WriteCheckoutAttemptAsync(orderId, null, null, null, ct);
    }

    /// <summary>
    /// Re-reads the row so only the checkout columns change: a full-row write from a read taken before a Stripe round
    /// trip would overwrite a concurrent order edit.
    /// </summary>
    private async Task WriteCheckoutAttemptAsync(
        Guid orderId, Guid? attemptId, string? sessionId, decimal? amountEur, CancellationToken ct)
    {
        var order = await repo.GetOrderByIdAsync(orderId, ct);
        if (order is null) return;
        order.CheckoutAttemptId = attemptId;
        order.CheckoutSessionId = sessionId;
        order.CheckoutAmountEur = amountEur;
        await repo.UpdateOrderAsync(order, ct);
    }

    /// <summary>
    /// Idempotent: a re-delivered event finding the row already in the target state no-ops. A terminal event arriving
    /// before <c>completed</c> records the payment directly in its terminal state, so the later completed can neither
    /// lose settlement nor recreate a failed payment as Pending.
    /// </summary>
    private async Task TransitionAsyncPaymentAsync(StoreCheckoutWebhookEvent evt, PaymentStatus target, CancellationToken ct)
    {
        if (evt.Session is not { } session)
        {
            logger.LogWarning("{Kind} event {EventId} did not contain a Session payload", evt.Kind, evt.EventId);
            return;
        }

        if (session.PaymentIntentId is not { } paymentIntentId)
        {
            logger.LogWarning("{Kind} session {SessionId} has no PaymentIntentId; skipping.", evt.Kind, session.SessionId);
            return;
        }

        var existing = await repo.GetPaymentByIntentIdAsync(paymentIntentId, ct);
        if (existing is null)
        {
            if (session.OrderId is { } orderId
                && session.AmountEur is { } amountEur && amountEur > 0)
            {
                await RecordStripePaymentCoreAsync(orderId, paymentIntentId, amountEur, target, ct);
                logger.LogInformation(
                    "Async {Kind} arrived before completed for order {OrderId} (PI {PaymentIntentId}); recorded {Status} payment directly.",
                    evt.Kind, orderId, paymentIntentId, target);
            }
            else
            {
                logger.LogWarning(
                    "{Kind} for PI {PaymentIntentId} found no matching payment; nothing to transition.",
                    evt.Kind, paymentIntentId);
            }
            return;
        }

        if (existing.Status == target)
            return; // re-delivery of an already-applied transition

        if (existing.Status != PaymentStatus.Pending)
        {
            // A non-Pending, non-target state (a Failed row getting a late success, or vice versa) is anomalous: log and
            // leave it rather than guess.
            logger.LogWarning(
                "{Kind} for PI {PaymentIntentId} found payment in unexpected state {Status}; leaving unchanged.",
                evt.Kind, paymentIntentId, existing.Status);
            return;
        }

        await repo.UpdatePaymentStatusAsync(existing.Id, target, ct);
        var action = target == PaymentStatus.Paid ? StoreAuditActions.StorePaymentSettled : StoreAuditActions.StorePaymentFailed;
        var verb = target == PaymentStatus.Paid ? "settled" : "failed";
        await audit.LogAsync(
            action, StoreAuditSubjectTypes.Payment, existing.Id,
            string.Create(CultureInfo.InvariantCulture, $"Stripe payment of {existing.AmountEur:0.00} {verb}"),
            "StripeWebhook",
            existing.OrderId, StoreAuditSubjectTypes.Order);
    }

    /// <summary>
    /// Defensive: removes an orphan Pending row for an expired session. Unreachable in practice, since Pending rows come
    /// from <c>completed</c>. Paid and Failed payments are never touched.
    /// </summary>
    private async Task HandleCheckoutSessionExpiredAsync(StoreCheckoutWebhookEvent evt, CancellationToken ct)
    {
        if (evt.Session is not { PaymentIntentId: { } paymentIntentId })
        {
            logger.LogDebug("checkout.session.expired event {EventId} has no PaymentIntentId; nothing to clean up.", evt.EventId);
            return;
        }

        var existing = await repo.GetPaymentByIntentIdAsync(paymentIntentId, ct);
        if (existing is null || existing.Status != PaymentStatus.Pending)
            return;

        await repo.DeletePaymentAsync(existing.Id, ct);
        await audit.LogAsync(
            StoreAuditActions.StorePaymentExpired, StoreAuditSubjectTypes.Payment, existing.Id,
            string.Create(CultureInfo.InvariantCulture, $"Removed orphan pending Stripe payment of {existing.AmountEur:0.00} after session expiry"),
            "StripeWebhook",
            existing.OrderId, StoreAuditSubjectTypes.Order);
    }

}
