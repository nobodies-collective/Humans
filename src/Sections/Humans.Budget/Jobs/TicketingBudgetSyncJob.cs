using Humans.Base.Interfaces;
using Humans.Budget.Contracts;
using Humans.Budget.Services;

namespace Humans.Budget.Jobs;

internal sealed class TicketingBudgetSyncJob(
    ITicketingBudgetService ticketingBudgetService,
    IBudgetService budgetService,
    ILogger<TicketingBudgetSyncJob> logger) : IRecurringJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var activeYear = await budgetService.GetActiveYearAsync(cancellationToken);
        if (activeYear is null)
        {
            logger.LogDebug("No active budget year, skipping ticketing budget sync");
            return;
        }

        logger.LogInformation("Starting ticketing budget sync for year {YearName}", activeYear.Name);

        var count = await ticketingBudgetService.SyncActualsAsync(activeYear.Id, cancellationToken);
        logger.LogInformation("Ticketing budget sync completed: {Count} line items synced", count);
    }
}
