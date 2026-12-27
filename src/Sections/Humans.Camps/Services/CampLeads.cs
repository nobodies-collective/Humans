using Humans.Audit.Contracts;
using Humans.Camps.Authorization;
using Humans.Roles.Contracts;

namespace Humans.Camps.Services;

/// <summary>
/// Who leads each camp: the holders of the camp's coordinator role in Roles. Until the <c>camps.move-leads</c> handover
/// has run, leads still held on a season count too; its retirement PR deletes that half.
/// </summary>
internal sealed class CampLeads(
    ICampRepository repo, IRoleService roles, IRoleWrite roleWrite, IAuditLogService auditLog) : IApplicationService
{
    /// <summary>One entry per camp and human.</summary>
    public async Task<IReadOnlyList<CampLead>> ListAsync(CancellationToken ct = default)
    {
        // Seasons first: a handover landing in between then shows a lead twice, never not at all.
        var onSeasons = await repo.GetSeasonLeadsAsync(ct);
        var onCamps = (await roles.GetRolesAsync(ct))
            .Where(r => r.IsCoordinator && string.Equals(r.Owner.Kind, CampOwner.Kind, StringComparison.Ordinal))
            .SelectMany(r => r.Holders.Select(h => new CampLead(h.AssignmentId, r.Owner.Id, h.UserId, h.AssignedAt)));
        return
        [
            .. onSeasons.Concat(onCamps)
                .GroupBy(l => (l.CampId, l.UserId))
                .Select(held => held.MinBy(l => l.AssignedAt)!),
        ];
    }

    /// <summary>Everyone holding a role in the events' seasons, each camp's leads in every one of its seasons.</summary>
    public async Task<IReadOnlyList<CampRoleHolder>> GetRoleHoldersAsync(
        IReadOnlyCollection<Guid> eventSettingsIds, CancellationToken ct = default) =>
        await repo.GetRoleHoldersAsync(eventSettingsIds, await ListAsync(ct), ct);

    /// <summary>False when they already lead the camp.</summary>
    public Task<bool> AddAsync(
        Guid campId, string campName, Guid userId, Guid actorUserId, CancellationToken ct = default) =>
        roleWrite.AddCoordinatorAsync(
            CampOwner.Of(campId), campName, CampSystemRoles.CampLeadName, userId, actorUserId, ct);

    /// <summary>Does nothing when they do not lead the camp.</summary>
    public async Task EndAsync(Guid campId, Guid userId, Guid actorUserId, CancellationToken ct = default)
    {
        if (await repo.DeleteSeasonLeadAsync(campId, userId, ct))
        {
            await auditLog.LogAsync(
                CampsAuditActions.CampRoleUnassigned, nameof(Camp), campId, "Unassigned camp role.", actorUserId,
                targetId: userId, targetType: AuditSubjectTypes.User);
        }

        await roleWrite.RemoveAsync(CampOwner.Of(campId), userId, actorUserId, ct);
    }

    /// <summary>For a camp being deleted.</summary>
    public Task DeleteRoleAsync(Guid campId, Guid actorUserId, CancellationToken ct = default) =>
        roleWrite.DeleteAllAsync(CampOwner.Of(campId), actorUserId, ct);
}
