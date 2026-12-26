using AwesomeAssertions;
using Humans.Tickets.Contracts;
using Humans.Tickets.Domain.Checkout;
using NodaTime;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Checkout;

/// <summary>
/// A platform that answers too slowly throws <see cref="TaskCanceledException"/>, which is not the caller giving up: it
/// is a failed call like any other.
/// </summary>
public sealed class TicketCheckoutServiceTimeoutTests : CheckoutServiceFixture
{
    private static readonly TaskCanceledException TooSlow = new("The request was canceled due to the configured HttpClient.Timeout.");

    [HumansFact]
    public async Task StartCheckout_PlatformTooSlow_RefusesOrder()
    {
        Platform.CreateOrderAsync(Arg.Any<PlatformOrderRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<PlatformOrderSession>(TooSlow));

        var result = await Service.StartCheckoutAsync(Buy(), BuyerId);

        result.Refusal.Should().Be("Tickets_Buy_PlatformFailed");
        Repo.Orders.Single().State.Should().Be(TicketCheckoutOrderState.Failed);
    }

    [HumansFact]
    public async Task Reconcile_FirstOrderTooSlow_ReachesNextOrder()
    {
        var (_, second) = await TwoOpenOrdersAsync();
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>()).Returns(Task.FromException<PlatformOrderStatus>(TooSlow));

        await Service.ReconcileOpenOrdersAsync();

        second.State.Should().Be(TicketCheckoutOrderState.Paid);
    }

    [HumansFact]
    public async Task Reconcile_ClosingTooSlow_LeavesOrderOpen()
    {
        var (first, second) = await TwoOpenOrdersAsync();
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>()).Returns(new PlatformOrderStatus(PlatformOrderState.Pending, null, null, null));
        Platform.CancelAsync("cs_1", Arg.Any<CancellationToken>()).Returns(Task.FromException(TooSlow));
        Clock.Advance(Duration.FromHours(2));

        await Service.ReconcileOpenOrdersAsync();

        first.State.Should().Be(TicketCheckoutOrderState.Pending);
        second.State.Should().Be(TicketCheckoutOrderState.Paid);
    }

    [HumansFact]
    public async Task Refund_PlatformTooSlow_StaysPendingUntilResent()
    {
        var order = await BuyPaidOrderAsync(Buy(), BuyerId);
        Platform.RefundAsync(Arg.Any<RefundRequest>(), Arg.Any<CancellationToken>()).Returns(
            Task.FromException<RefundResult>(TooSlow), Task.FromResult(new RefundResult(RefundState.Succeeded, "re_1", null)));

        var result = await Service.As(Caller, Guid.NewGuid()).RefundAsync(order.Id, 5000, "can't come", Guid.NewGuid());

        result.Refusal.Should().BeNull();
        var refund = Repo.Refunds.Single().Refund;
        refund.State.Should().Be(RefundState.Pending);
        await Service.ReconcileOpenOrdersAsync();
        Repo.Refunds.Single().Refund.State.Should().Be(RefundState.Succeeded);
        await Platform.Received(2).RefundAsync(Arg.Is<RefundRequest>(r => r.RefundId == refund.Id), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task Reconcile_CallerCancels_StopsRun()
    {
        var (_, second) = await TwoOpenOrdersAsync();
        using var shutdown = new CancellationTokenSource();
        Platform.GetStatusAsync("cs_1", Arg.Any<CancellationToken>()).Returns<PlatformOrderStatus>(_ =>
        {
            shutdown.Cancel();
            throw new TaskCanceledException("A task was canceled.", null, shutdown.Token);
        });

        var run = () => Service.ReconcileOpenOrdersAsync(shutdown.Token);

        await run.Should().ThrowAsync<OperationCanceledException>();
        second.State.Should().Be(TicketCheckoutOrderState.Pending);
    }

    /// <summary>Both unpaid here; the platform already has the second one's payment.</summary>
    private async Task<(TicketCheckoutOrder First, TicketCheckoutOrder Second)> TwoOpenOrdersAsync()
    {
        var first = (await Service.StartCheckoutAsync(Buy(), BuyerId)).OrderId;
        var second = (await Service.StartCheckoutAsync(Buy(), OtherBuyerId)).OrderId;
        Platform.GetStatusAsync("cs_2", Arg.Any<CancellationToken>()).Returns(new PlatformOrderStatus(PlatformOrderState.Paid, 0, "card", Now));
        return (Repo.Orders.Single(o => o.Id == first), Repo.Orders.Single(o => o.Id == second));
    }
}
