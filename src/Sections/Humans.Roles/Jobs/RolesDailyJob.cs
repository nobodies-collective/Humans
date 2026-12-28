using Humans.Base.Interfaces;
using Humans.Roles.Services;

namespace Humans.Roles.Jobs;

internal sealed class RolesDailyJob(IRoleHandoverService handovers) : IRecurringJob
{
    /// <summary>Cron's job id: renaming it orphans the run history.</summary>
    public const string JobId = "roles-daily";

    public Task ExecuteAsync(CancellationToken ct = default) => handovers.RunDailyAsync(ct);
}
