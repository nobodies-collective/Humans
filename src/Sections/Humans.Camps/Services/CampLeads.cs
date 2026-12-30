using Humans.Camps.Authorization;
using Humans.Roles.Contracts;

namespace Humans.Camps.Services;

/// <summary>
/// Who leads each camp: the holders of the camp's coordinator role in Roles.
/// </summary>
internal sealed class CampLeads(
    ICampRepository repo, IRoleService roles, IRoleWrite roleWrite, IRoleSeeding roleSeeding) : IApplicationService
{
    /// <summary>One entry per camp and human.</summary>
    public async Task<IReadOnlyList<CampLead>> ListAsync(CancellationToken ct = default) =>
        [.. (await roles.GetRolesAsync(ct))
            .Where(r => r.IsCoordinator && string.Equals(r.Owner.Kind, CampOwner.Kind, StringComparison.Ordinal))
            .SelectMany(r => r.Holders.Select(h => new CampLead(r.Owner.Id, h.UserId)))];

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
    public Task EndAsync(Guid campId, Guid userId, CancellationToken ct = default) =>
        roleWrite.RemoveAsync(CampOwner.Of(campId), userId, ct);

    private static RoleInfo Require(RoleResult result) =>
        result.Role ?? throw new InvalidOperationException($"Roles refused: {result.Refusal}");
}
