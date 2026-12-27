using AwesomeAssertions;
using Humans.Holded.Contracts;
using Humans.Holded.Services;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Humans.Holded.Tests;

public sealed class HoldedTreasuryAccountsTests
{
    private readonly IHoldedClient _client = Substitute.For<IHoldedClient>();
    private readonly FakeClock _clock = new(Instant.FromUtc(2026, 12, 27, 12, 0));
    private readonly HoldedTreasuryAccounts _accounts;

    public HoldedTreasuryAccountsTests()
    {
        _client.IsConfigured.Returns(true);
        _client.ListTreasuryAccountsAsync(Arg.Any<CancellationToken>())
            .Returns([new HoldedTreasuryAccountInfo("gw-1", "Stripe", IsGateway: true, 44100003)]);
        _accounts = TestTreasuryAccounts.Of(_client, _clock);
    }

    [HumansFact]
    public async Task List_WithinTheHour_CallsHoldedOnce()
    {
        await _accounts.ListAsync();
        _clock.Advance(Duration.FromMinutes(59));
        (await _accounts.ListAsync()).Should().ContainSingle();
        await _client.Received(1).ListTreasuryAccountsAsync(Arg.Any<CancellationToken>());

        _clock.Advance(Duration.FromMinutes(1));
        await _accounts.ListAsync();
        await _client.Received(2).ListTreasuryAccountsAsync(Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task List_HoldedUnconfigured_IsNullWithoutACall()
    {
        _client.IsConfigured.Returns(false);

        (await _accounts.ListAsync()).Should().BeNull();
        await _client.DidNotReceiveWithAnyArgs().ListTreasuryAccountsAsync();
    }

    [HumansFact]
    public async Task List_RefreshFails_IsNullUntilTheNextTry()
    {
        await _accounts.ListAsync();
        _clock.Advance(Duration.FromHours(1));
        _client.ListTreasuryAccountsAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new HoldedTransientException("down"));

        (await _accounts.ListAsync()).Should().BeNull();
        (await _accounts.ListAsync()).Should().BeNull();
        await _client.Received(2).ListTreasuryAccountsAsync(Arg.Any<CancellationToken>());

        _clock.Advance(Duration.FromMinutes(1));
        await _accounts.ListAsync();
        await _client.Received(3).ListTreasuryAccountsAsync(Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task List_HoldedTooSlow_IsNull()
    {
        _client.ListTreasuryAccountsAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        (await _accounts.ListAsync()).Should().BeNull();
    }
}
