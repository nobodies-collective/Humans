using Humans.Holded.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;

namespace Humans.Holded.Tests;

internal static class TestTreasuryAccounts
{
    public static HoldedTreasuryAccounts Of(IHoldedClient client, IClock? clock = null) =>
        new(new ServiceCollection().AddSingleton(client).BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            clock ?? new FakeClock(Instant.FromUtc(2026, 12, 27, 12, 0)), NullLogger<HoldedTreasuryAccounts>.Instance);
}
