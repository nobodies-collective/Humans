using Humans.Google.Contracts;
using Humans.Monitor.Services;
using NodaTime;
using Humans.Base.Interfaces;

namespace Humans.Monitor.Jobs;

internal sealed class DriveActivityMonitorJob(
    IDriveActivityMonitorService monitorService,
    IGoogleDriveActivityClient googleClient,
    ILogger<DriveActivityMonitorJob> logger,
    IClock clock) : IRecurringJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!googleClient.IsConfigured)
        {
            logger.LogWarning("Skipping Drive activity monitor check because Google Workspace is not configured");
            return;
        }

        logger.LogInformation("Starting Drive activity monitor check at {Time}", clock.GetCurrentInstant());

        try
        {
            var anomalyCount = await monitorService.CheckForAnomalousActivityAsync(cancellationToken);

            if (anomalyCount > 0)
            {
                logger.LogWarning("Drive activity monitor completed: {AnomalyCount} anomalous change(s) detected",
                    anomalyCount);
            }
            else
            {
                logger.LogInformation("Drive activity monitor completed: no anomalies detected");
            }

        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Drive activity monitor interrupted by shutdown");
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during Drive activity monitor check");
            throw;
        }
    }
}
