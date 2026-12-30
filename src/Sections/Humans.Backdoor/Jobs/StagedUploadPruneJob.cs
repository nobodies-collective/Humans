using Humans.Backdoor.Services;
using Humans.Base.Interfaces;

namespace Humans.Backdoor.Jobs;

/// <summary>Deletes staged uploads no tool took within the hour.</summary>
internal sealed class StagedUploadPruneJob(StagedUploadService uploads, ILogger<StagedUploadPruneJob> logger) : IRecurringJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var deleted = await uploads.PruneAsync(cancellationToken);
        if (deleted > 0)
            logger.LogInformation("Staged-upload prune deleted {Count} unused upload(s)", deleted);
    }
}
