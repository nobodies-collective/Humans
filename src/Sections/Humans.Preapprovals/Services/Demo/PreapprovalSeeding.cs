using Humans.Audit.Contracts;
using Humans.Base.Interfaces;
using Humans.Preapprovals.Contracts;
using Humans.Preapprovals.Data;
using Humans.Preapprovals.Domain;
using NodaTime;

namespace Humans.Preapprovals.Services.Demo;

/// <summary>
/// The demo stories' writes. The normal commands email and notify people, stamp everything with today's date and refuse
/// a past deadline, so these store the row as given and tell nobody. They take the actor and check no permission: only
/// the demo stories use this, and Production never registers it.
/// </summary>
internal sealed class PreapprovalSeeding(
    IPreapprovalRepository repository, IAuditLogService auditLog, IClock clock) : IApplicationService
{
    public Task<PreapprovalProgram?> GetProgramAsync(Guid programId, CancellationToken ct) =>
        repository.GetProgramAsync(programId, ct);

    public Task<PreapprovalGrant?> GetGrantAsync(Guid grantId, CancellationToken ct) =>
        repository.GetGrantAsync(grantId, ct);

    public async Task AddProgramAsync(PreapprovalProgram program, Guid actorUserId, CancellationToken ct)
    {
        if (await repository.GetProgramAsync(program.Id, ct) is not null) return;
        await repository.AddProgramAsync(program, ct);
        await auditLog.LogAsync(PreapprovalsAuditActions.PreapprovalProgramCreated, PreapprovalsAuditSubjectTypes.Program,
            program.Id, $"Demo: program \"{program.Name}\" added.", actorUserId);
    }

    public async Task AddGrantAsync(PreapprovalGrant grant, Guid actorUserId, CancellationToken ct)
    {
        if (await repository.GetGrantAsync(grant.Id, ct) is not null) return;
        await repository.AddGrantsAsync([grant], ct);
        await AuditAsync(grant.Status == GrantStatus.Applied
                ? PreapprovalsAuditActions.PreapprovalGrantApplied
                : PreapprovalsAuditActions.PreapprovalGrantIssued,
            grant, $"added as {grant.Status}", actorUserId);
    }

    /// <summary>Ends a grant that is still open, as a manager would: an application is declined, a promise revoked.</summary>
    public async Task EndGrantAsync(Guid grantId, Guid actorUserId, CancellationToken ct)
    {
        if (await repository.GetGrantAsync(grantId, ct) is not
            { Status: GrantStatus.Applied or GrantStatus.Open or GrantStatus.Claimed } grant)
            return;

        var declined = grant.Status == GrantStatus.Applied;
        var now = clock.GetCurrentInstant();
        grant.Status = declined ? GrantStatus.Declined : GrantStatus.Revoked;
        grant.UpdatedAt = now;
        if (declined)
        {
            grant.DecidedByUserId = actorUserId;
            grant.DecidedAt = now;
        }
        await repository.UpdateGrantAsync(grant, ct);
        await AuditAsync(declined
                ? PreapprovalsAuditActions.PreapprovalGrantDeclined
                : PreapprovalsAuditActions.PreapprovalGrantRevoked,
            grant, declined ? "declined" : "revoked", actorUserId);
    }

    public async Task CloseProgramAsync(Guid programId, Guid actorUserId, CancellationToken ct)
    {
        if (await repository.GetProgramAsync(programId, ct) is not { Status: ProgramStatus.Open } program) return;
        program.Status = ProgramStatus.Closed;
        program.UpdatedAt = clock.GetCurrentInstant();
        await repository.UpdateProgramAsync(program, [], [], ct);
        await auditLog.LogAsync(PreapprovalsAuditActions.PreapprovalProgramClosed, PreapprovalsAuditSubjectTypes.Program,
            program.Id, $"Demo: program \"{program.Name}\" closed.", actorUserId);
    }

    private Task AuditAsync(AuditActionDefinition action, PreapprovalGrant grant, string what, Guid actorUserId) =>
        auditLog.LogAsync(action, PreapprovalsAuditSubjectTypes.Grant, grant.Id,
            $"Demo: pre-approval of {PreapprovalService.Euros(grant.MaxAmount)} {what}.", actorUserId,
            targetId: grant.ProgramId, targetType: PreapprovalsAuditSubjectTypes.Program);
}
