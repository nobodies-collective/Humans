using NodaTime;
using Humans.Base.Interfaces;
using Humans.Governance.Contracts;
using Humans.Governance.Services;

namespace Humans.Governance.Jobs;

/// <summary>
/// Nothing waits on this job: tier reads and body rosters ignore a lapsed term by date. It
/// rewrites the stored tier and audits the change.
/// </summary>
internal sealed class MembershipTierExpiryJob(
    MembershipTierService governance,
    ILogger<MembershipTierExpiryJob> logger,
    IClock clock) : IRecurringJob
{
    private static readonly MembershipTier[] ExpiringTiers = [MembershipTier.Asociado, MembershipTier.Colaborador];

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var today = clock.GetCurrentInstant().InUtc().Date;
            var total = 0;
            foreach (var tier in ExpiringTiers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                total += (await governance.ExpireAsync(tier, today, cancellationToken)).Count;
            }

            logger.LogInformation("Membership tier expiry finished; downgraded {Count} member(s)", total);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Membership tier expiry cancelled during shutdown");
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during membership tier expiry");
            throw;
        }
    }
}
