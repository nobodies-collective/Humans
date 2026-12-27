using Humans.Base.Caching;
using Humans.Holded.Contracts;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace Humans.Holded.Services;

/// <summary>Holded's treasury list, kept in memory so a page view rarely costs an API call.</summary>
internal sealed class HoldedTreasuryAccounts(
    IServiceScopeFactory scopes, IClock clock, ILogger<HoldedTreasuryAccounts> logger)
    : TrackedCache<byte, HoldedTreasuryAccounts.Fetch>("Holded.TreasuryAccounts", warmOnStartup: false, logger)
{
    private static readonly Duration Fresh = Duration.FromHours(1);
    private static readonly Duration AfterFailure = Duration.FromMinutes(1);

    // A settings page waits on this read, and the client alone may wait a minute after a 429.
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    /// <summary><see cref="Accounts"/> is null after a failure.</summary>
    internal sealed record Fetch(IReadOnlyList<HoldedTreasuryAccountInfo>? Accounts, Instant StaleAt);

    public async Task<IReadOnlyList<HoldedTreasuryAccountInfo>?> ListAsync(CancellationToken ct = default)
    {
        var now = clock.GetCurrentInstant();
        if (TryGet(0, out var cached) && cached.StaleAt > now) return cached.Accounts;

        await using var scope = scopes.CreateAsyncScope();
        var client = scope.ServiceProvider.GetRequiredService<IHoldedClient>();
        if (!client.IsConfigured) return null;

        IReadOnlyList<HoldedTreasuryAccountInfo>? accounts = null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ReadTimeout);
        try
        {
            accounts = await client.ListTreasuryAccountsAsync(timeout.Token);
        }
        catch (HoldedApiException ex)
        {
            logger.LogWarning("Holded's treasury accounts could not be read: {Reason}", ex.Message);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Holded's treasury accounts could not be read within {Seconds} seconds", ReadTimeout.TotalSeconds);
        }

        Set(0, new Fetch(accounts, now + (accounts is null ? AfterFailure : Fresh)));
        return accounts;
    }
}
