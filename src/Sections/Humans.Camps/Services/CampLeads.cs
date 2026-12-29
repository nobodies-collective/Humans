using Humans.Audit.Contracts;
using Humans.Camps.Authorization;
using Humans.Roles.Contracts;

namespace Humans.Camps.Services;

/// <summary>
/// Who leads each camp: the holders of the camp's coordinator role in Roles. Until the <c>camps.move-leads</c> handover
/// has run, leads still held on a season count too; its retirement PR deletes that half.
/// </summary>
internal sealed class CampLeads(
    ICampRepository repo, IRoleService roles, IRoleWrite roleWrite, IRoleSeeding roleSeeding,
    IAuditLogService auditLog) : IApplicationService
{
    /// <summary>One entry per camp and human.</summary>
    public async Task<IReadOnlyList<CampLead>> ListAsync(CancellationToken ct = default)
    {
        // Seasons first: a handover landing in between then shows a lead twice, never not at all.
        var onSeasons = await ListOnSeasonsAsync(ct);
        var onCamps = (await roles.GetRolesAsync(ct))
            .Where(r => r.IsCoordinator && string.Equals(r.Owner.Kind, CampOwner.Kind, StringComparison.Ordinal))
            .SelectMany(r => r.Holders.Select(h => new CampLead(r.Owner.Id, h.UserId)));
        return [.. onSeasons.Concat(onCamps).DistinctBy(l => (l.CampId, l.UserId))];
    }

    /// <summary>Those the handover still has to move, one entry per season.</summary>
    public Task<IReadOnlyList<CampLead>> ListOnSeasonsAsync(CancellationToken ct = default) =>
        repo.GetSeasonLeadsAsync(ct);

    /// <summary>
    /// The camps whose lead role this person may fill: those they lead, and one they registered that is waiting for
    /// approval and has no lead, so that registering it can make them its first.
    /// </summary>
    public async Task<IReadOnlySet<Guid>> ListManagedAsync(Guid userId, CancellationToken ct = default)
    {
        var leads = await ListAsync(ct);
        var led = leads.Select(l => l.CampId).ToHashSet();
        return leads.Where(l => l.UserId == userId).Select(l => l.CampId)
            .Concat((await repo.GetPendingRegistrationsAsync(userId, ct)).Where(id => !led.Contains(id)))
            .ToHashSet();
    }

    /// <summary>Everyone holding a role in the events' seasons, each camp's leads in every one of its seasons.</summary>
    public async Task<IReadOnlyList<CampRoleHolder>> GetRoleHoldersAsync(
        IReadOnlyCollection<Guid> eventSettingsIds, CancellationToken ct = default) =>
        await repo.GetRoleHoldersAsync(eventSettingsIds, await ListAsync(ct), ct);

    /// <summary>How many leads each camp has places for. A camp without a lead role is left out.</summary>
    public async Task<IReadOnlyDictionary<Guid, int>> GetSlotCountsAsync(CancellationToken ct = default) =>
        (await roles.GetRolesAsync(ct))
            .Where(r => r.IsCoordinator && string.Equals(r.Owner.Kind, CampOwner.Kind, StringComparison.Ordinal))
            .ToDictionary(r => r.Owner.Id, r => r.SlotCount);

    /// <summary>Makes the signed-in person the first lead of the camp they just registered.</summary>
    public async Task AddFirstAsync(Guid campId, Guid userId, CancellationToken ct = default)
    {
        var slots = (await repo.GetSpecialDefinitionAsync(CampSpecialRole.Lead, ct))?.SlotCount ?? CampSystemRoles.CampLeadSlotCount;
        var role = Require(await roleWrite.CreateAsync(CampOwner.Of(campId), new RoleInput(
            CampSystemRoles.CampLeadName, CustomSlug: null, Description: null, slots, Priorities: [], SortOrder: 0,
            RolePeriod.YearRound, EstimatedHours: null, IsPublic: true, IsCoordinator: true, PermissionKeys: []), ct));
        Require(await roleWrite.AssignAsync(role.Id, userId, ct));
    }

    /// <summary>Seed only.</summary>
    public Task SeedAsync(Guid campId, Guid userId, CancellationToken ct = default) =>
        roleSeeding.SeedCoordinatorsAsync(CampOwner.Of(campId), [userId], ct);

    /// <summary>For someone leaving the camp: takes them out of every role it has.</summary>
    public async Task EndAsync(Guid campId, Guid userId, CancellationToken ct = default)
    {
        await EndOnSeasonsAsync(campId, userId, ct);
        await roleWrite.RemoveAsync(CampOwner.Of(campId), userId, ct);
    }

    /// <summary>False when no season of the camp holds them as a lead.</summary>
    public async Task<bool> EndOnSeasonsAsync(Guid campId, Guid userId, CancellationToken ct = default)
    {
        if (!await repo.DeleteSeasonLeadAsync(campId, userId, ct)) return false;
        await auditLog.LogAsync(
            CampsAuditActions.CampRoleUnassigned, nameof(Camp), campId, "Unassigned camp role.",
            targetId: userId, targetType: AuditSubjectTypes.User);
        return true;
    }

    /// <summary>For a camp being deleted: takes everyone out of every role it has.</summary>
    public async Task EndAllAsync(Guid campId, CancellationToken ct = default)
    {
        var owner = CampOwner.Of(campId);
        var holders = (await roles.GetRolesAsync(ct)).Where(r => r.Owner == owner).SelectMany(r => r.Holders);
        foreach (var userId in holders.Select(h => h.UserId).Distinct())
            await roleWrite.RemoveAsync(owner, userId, ct);
    }

    private static RoleInfo Require(RoleResult result) =>
        result.Role ?? throw new InvalidOperationException($"Roles refused: {result.Refusal}");
}
