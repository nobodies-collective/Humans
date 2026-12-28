using AwesomeAssertions;
using NodaTime;
using NSubstitute;

namespace Humans.Tickets.Tests.Services.Checkout;

public sealed class TicketCheckoutServiceEventErasureTests : CheckoutServiceFixture
{
    // Strike ends 2027-06-09; the 30-day hold ends at the start of 2027-07-10 in Madrid.
    private static readonly Instant HoldPassed = Instant.FromUtc(2027, 7, 10, 5, 0);

    [HumansFact]
    public async Task EraseHeldEventData_HoldPassed_ErasesOnceWithAudit()
    {
        Ticketing.PlatformEventRef = "nowhere2027";
        Clock.Reset(HoldPassed);

        (await Service.EraseHeldEventDataAsync()).Should().Be(1);
        (await Service.EraseHeldEventDataAsync()).Should().Be(0);

        await Platform.Received(1).EraseEventPersonalDataAsync("nowhere2027", Arg.Any<CancellationToken>());
        Repo.Settings.Single().PersonalDataErasedAt.Should().Be(HoldPassed);
        await Audit.Received(1).LogAsync(TicketsAuditActions.TicketEventPersonalDataErased, Arg.Any<string>(), Ticketing.Id,
            Arg.Is<string>(d => d.Contains("30 day(s)", StringComparison.Ordinal)), Arg.Any<string>());
    }

    [HumansFact]
    public async Task EraseHeldEventData_BeforeHold_LeavesEvent()
    {
        Clock.Reset(HoldPassed - Duration.FromDays(1));

        (await Service.EraseHeldEventDataAsync()).Should().Be(0);

        await Platform.DidNotReceive().EraseEventPersonalDataAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task EraseHeldEventData_ShorterHoldSetting_ErasesEarlier()
    {
        HoldingsInner.GetPostEventHoldDaysAsync(Arg.Any<CancellationToken>()).Returns(5);
        Clock.Reset(Instant.FromUtc(2027, 6, 15, 5, 0));

        (await Service.EraseHeldEventDataAsync()).Should().Be(1);
    }

    [HumansFact]
    public async Task EraseHeldEventData_PlatformFails_RetriesNextRun()
    {
        Clock.Reset(HoldPassed);
        Platform.EraseEventPersonalDataAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new HttpRequestException("down")), Task.CompletedTask);

        (await Service.EraseHeldEventDataAsync()).Should().Be(0);
        Repo.Settings.Single().PersonalDataErasedAt.Should().BeNull();
        (await Service.EraseHeldEventDataAsync()).Should().Be(1);
    }
}
