using Humans.Base.Interfaces;
using Humans.Users.Services;

namespace Humans.Users.Jobs;

/// <summary>The schedule and failure boundary; the work is <see cref="UnfinishedSignupService.FollowUpAsync"/>.</summary>
internal sealed class FollowUpUnfinishedSignupsJob(
    UnfinishedSignupService unfinishedSignups,
    ILogger<FollowUpUnfinishedSignupsJob> logger) : IRecurringJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await unfinishedSignups.FollowUpAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Unfinished signup follow-up interrupted by shutdown");
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error following up on unfinished signups");
            throw;
        }
    }
}
