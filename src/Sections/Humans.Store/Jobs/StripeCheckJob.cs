using Humans.Base.Interfaces;
using Humans.Store.Services;
using Humans.Stripe.Contracts;

namespace Humans.Store.Jobs;

/// <summary>The standing check of the Store's Stripe account against the orders: the payments page, without anyone opening it.</summary>
internal sealed class StripeCheckJob(Service store, IStripeService stripe, ILogger<StripeCheckJob> logger) : IRecurringJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!stripe.IsStoreCheckoutConfigured)
        {
            logger.LogInformation("Store Stripe check skipped: no Store Stripe key is set");
            return;
        }

        var report = await store.SettleStripeRefundsAsync(cancellationToken);
        if (!report.StripeQueried || !report.CheckoutsQueried)
            logger.LogError("Store Stripe check is incomplete: Stripe's transactions or checkouts could not be read");

        var differing = report.Rows.Where(r => r.RequiresReview).ToList();
        if (differing.Count > 0)
            logger.LogError("Store Stripe check: {Count} difference(s) between Stripe and Humans, see /Store/Admin/Payments: {Differences}",
                differing.Count, string.Join(", ", differing.Select(r => $"{r.Reference} {r.Status}")));
        else if (report.IsReconciled)
            logger.LogInformation("Store Stripe check: Stripe and Humans agree");
    }
}
