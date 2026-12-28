using Humans.Base.Interfaces;
using Humans.Tickets.Services.Forecast;

namespace Humans.Tickets.Jobs;

internal sealed class TicketForecastJob(TicketForecastService forecasts, ILogger<TicketForecastJob> logger) : IRecurringJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var taken = await forecasts.TakeSnapshotsAsync(cancellationToken);
        logger.LogInformation("Attendance forecast updated for {Count} event(s)", taken);
    }
}
