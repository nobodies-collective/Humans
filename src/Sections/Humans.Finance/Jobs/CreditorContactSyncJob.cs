using Humans.Base.Interfaces;
using Humans.Finance.Services;

namespace Humans.Finance.Jobs;

/// <summary>After Holded's nightly sync. Without <c>HOLDED_API_KEY_V2</c> (previews, local dev) it does nothing.</summary>
internal sealed class CreditorContactSyncJob(IFinanceAdminService finance) : IRecurringJob
{
    internal const string JobId = "finance-creditor-link-check";

    public Task ExecuteAsync(CancellationToken cancellationToken = default) => finance.SyncCreditorContactsAsync(cancellationToken);
}
