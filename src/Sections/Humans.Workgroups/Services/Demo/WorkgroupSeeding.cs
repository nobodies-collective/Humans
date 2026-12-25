using Humans.Audit.Contracts;
using Humans.Base.Helpers;
using Humans.Base.Interfaces;
using Humans.Workgroups.Data;
using Humans.Workgroups.Domain;
using NodaTime;

namespace Humans.Workgroups.Services.Demo;

/// <summary>
/// The demo story's writes. The normal commands stamp everything with today's date, email the Board and the
/// coordinators, make a Drive folder and create an account in Holded; these store a whole group as given and call
/// nobody. They take the actor and check no permission: only the demo story uses this, and Production never registers it.
/// </summary>
internal sealed class WorkgroupSeeding(
    IWorkgroupRepository repository, CachingWorkgroupService register, IAuditLogService auditLog, IClock clock)
    : IApplicationService
{
    public async Task<bool> ExistsAsync(Guid workgroupId, CancellationToken ct) =>
        await repository.GetWorkgroupAsync(workgroupId, ct) is not null;

    public async Task AddAsync(Workgroup workgroup, Guid actorUserId, CancellationToken ct)
    {
        if (await ExistsAsync(workgroup.Id, ct)) return;

        // Ended groups keep their address, so a second demo generation needs new ones.
        var baseSlug = SlugHelper.GenerateSlug(workgroup.Name);
        workgroup.Slug = baseSlug;
        for (var suffix = 2; await repository.SlugTakenAsync(workgroup.Slug, ct: ct); suffix++)
            workgroup.Slug = $"{baseSlug}-{suffix}";

        await repository.AddWorkgroupAsync(workgroup, ct);
        register.Clear();
        await auditLog.LogAsync(WorkgroupsAuditActions.WorkgroupRegisteredExisting, WorkgroupsAuditSubjectTypes.Workgroup,
            workgroup.Id, $"Demo: added '{workgroup.Name}' to the register as {workgroup.Status}", actorUserId);
    }

    /// <summary>Ends a group that is still open, as the Board would: an application is refused, an active group closed.</summary>
    public async Task EndAsync(Guid workgroupId, string reasons, Guid actorUserId, CancellationToken ct)
    {
        if (await repository.GetWorkgroupAsync(workgroupId, ct) is not
            { Status: WorkgroupStatus.Applied or WorkgroupStatus.Referred or WorkgroupStatus.Active } workgroup)
            return;

        var now = clock.GetCurrentInstant();
        var refused = workgroup.Status != WorkgroupStatus.Active;
        workgroup.Status = refused ? WorkgroupStatus.Refused : WorkgroupStatus.Dormant;
        workgroup.DormantReason = refused ? null : WorkgroupDormantReason.Quiet;
        workgroup.EndedAt = refused ? null : now;
        workgroup.Reasons = reasons;
        workgroup.UpdatedAt = now;
        var pending = workgroup.Members.Where(m => m.LeftAt is null && m.IsPending == true).ToList();
        foreach (var member in pending) member.LeftAt = now;
        await repository.UpdateWorkgroupAsync(workgroup, ct,
        [
            new WorkgroupLogEntry
            {
                Id = Guid.NewGuid(),
                WorkgroupId = workgroup.Id,
                Kind = refused ? WorkgroupLogKind.Refused : WorkgroupLogKind.Ended,
                OccurredOn = now.InUtc().Date,
                Body = reasons,
                CreatedAt = now,
                UpdatedAt = now,
            },
        ], pending);
        register.Clear();
        await auditLog.LogAsync(
            refused ? WorkgroupsAuditActions.WorkgroupRefused : WorkgroupsAuditActions.WorkgroupClosed,
            WorkgroupsAuditSubjectTypes.Workgroup, workgroup.Id, $"Demo: ended '{workgroup.Name}'. {reasons}", actorUserId);
    }
}
