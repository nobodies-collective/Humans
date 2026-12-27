using Humans.Base.Interfaces;
using Humans.Consent.Services;

namespace Humans.Consent.Jobs;

internal sealed class CheckNamesJob(NameCheckService names) : IRecurringJob
{
    public Task ExecuteAsync(CancellationToken cancellationToken = default) => names.RunWeeklyAsync(cancellationToken);
}
