using Humans.Camps.Authorization;
using Humans.Roles.Contracts;

namespace Humans.Camps.Services;

/// <summary>
/// Who does what in a camp's season: the holders of the season's roles in Roles, and the camp's leads. Until the
/// <c>camps.move-season-roles</c> handover has run, people still assigned in Camps count too; its retirement PR deletes
/// that half.
/// </summary>
internal sealed class CampSeasonRoles(
    ICampRepository repo, CampLeads leads, IRoleService roles, IRoleWrite roleWrite,
    ILogger<CampSeasonRoles> logger) : IApplicationService
{
    private async Task<ILookup<Guid, RoleInfo>> ListBySeasonAsync(CancellationToken ct) =>
        (await roles.GetRolesAsync(ct))
            .Where(r => string.Equals(r.Owner.Kind, CampSeasonOwner.Kind, StringComparison.Ordinal))
            .ToLookup(r => r.Owner.Id);

    /// <summary>
    /// Everyone holding a catalogue role in the events' seasons, each camp's leads in every one of its seasons. A role in
    /// Roles belongs to the definition with its name.
    /// </summary>
    public async Task<IReadOnlyList<CampRoleHolder>> GetHoldersAsync(
        IReadOnlyCollection<Guid> eventSettingsIds, CancellationToken ct = default)
    {
        if (eventSettingsIds.Count == 0) return [];
        // Camps' own first: a handover landing in between then shows a holder twice, never not at all.
        var unmoved = await repo.GetUnmovedHoldersAsync(eventSettingsIds, ct);
        var bySeason = await ListBySeasonAsync(ct);
        var byCamp = (await leads.ListAsync(ct)).ToLookup(l => l.CampId);
        var definitions = await repo.ListDefinitionsAsync(includeDeactivated: true, ct);
        var leadRole = definitions.FirstOrDefault(d => d.SpecialRole == CampSpecialRole.Lead);
        var byName = definitions.Where(d => d.SpecialRole != CampSpecialRole.Lead)
            .ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);

        var held = new List<CampRoleHolder>(unmoved);
        foreach (var (seasonId, campId, eventSettingsId) in await repo.ListSeasonsAsync(eventSettingsIds, ct))
        {
            foreach (var role in bySeason[seasonId])
            {
                if (byName.TryGetValue(role.Name, out var definition))
                    held.AddRange(role.Holders.OrderBy(h => h.Slot)
                        .Select(h => new CampRoleHolder(null, definition, seasonId, eventSettingsId, h.UserId)));
            }

            if (leadRole is not null)
                held.AddRange(byCamp[campId].Select(l =>
                    new CampRoleHolder(l.SeasonAssignmentId, leadRole, seasonId, eventSettingsId, l.UserId)));
        }

        return [.. held.DistinctBy(h => (h.CampSeasonId, h.Definition.Id, h.UserId))];
    }

    /// <summary>How many places each season has for each of its roles, by role name. A role it doesn't have is left out.</summary>
    public async Task<IReadOnlyDictionary<(Guid CampSeasonId, string Name), int>> GetSlotCountsAsync(CancellationToken ct = default) =>
        (await ListBySeasonAsync(ct)).SelectMany(season => season)
            .ToDictionary(r => (r.Owner.Id, r.Name.ToUpperInvariant()), r => r.SlotCount);

    /// <summary>Adds the leads, workshop leads and members' roles, which are read fresh from Roles and never cached.</summary>
    public async Task<IReadOnlyList<CampInfo>> FillAsync(IReadOnlyList<CampInfo> camps, CancellationToken ct = default)
    {
        var eventIds = camps.SelectMany(c => c.Seasons).Select(s => s.EventSettingsId).Distinct().ToList();
        var unmoved = await repo.GetUnmovedHoldersAsync(eventIds, ct);
        var leadIds = (await leads.ListAsync(ct)).ToLookup(l => l.CampId, l => l.UserId);
        var held = unmoved.Where(h => h.Definition.IsActive)
            .Select(h => (h.CampSeasonId, h.UserId, h.Definition.Name, h.Definition.SortOrder))
            .Concat((await ListBySeasonAsync(ct)).SelectMany(season => season)
                .SelectMany(r => r.Holders.Select(h => (CampSeasonId: r.Owner.Id, h.UserId, r.Name, r.SortOrder))))
            .DistinctBy(h => (h.CampSeasonId, h.UserId, h.Name.ToUpperInvariant()))
            .ToLookup(h => h.CampSeasonId);

        return [.. camps.Select(camp => camp with
        {
            LeadUserIds = [.. leadIds[camp.Id]],
            Seasons = [.. camp.Seasons.Select(season => season with
            {
                WorkshopLeadUserIds = [.. held[season.Id]
                    .Where(h => string.Equals(h.Name, CampSystemRoles.WorkshopLeadName, StringComparison.OrdinalIgnoreCase))
                    .Select(h => h.UserId)],
                Members = [.. season.Members.Select(m => m.Status != CampMemberStatus.Active ? m : m with
                {
                    Roles =
                    [
                        .. leadIds[camp.Id].Where(id => id == m.UserId)
                            .Select(_ => (CampSystemRoles.CampLeadName, CampSystemRoles.CampLeadSortOrder)),
                        .. held[season.Id].Where(h => h.UserId == m.UserId).Select(h => (h.Name, h.SortOrder)),
                    ],
                })],
            })],
        })];
    }

    /// <summary>
    /// Gives each season the catalogue's roles, with the places a camp of its size needs, as the signed-in person. A place
    /// someone holds is never taken away.
    /// </summary>
    /// <param name="sizes">Expected humans by season.</param>
    /// <param name="ct">The request's cancellation token.</param>
    public async Task SyncAsync(IReadOnlyDictionary<Guid, int> sizes, CancellationToken ct = default)
    {
        if (sizes.Count == 0) return;
        var definitions = (await repo.ListDefinitionsAsync(includeDeactivated: true, ct))
            .Where(d => d.SpecialRole != CampSpecialRole.Lead)
            .ToList();
        var existing = await ListBySeasonAsync(ct);
        foreach (var (seasonId, people) in sizes)
        {
            foreach (var definition in definitions)
            {
                var role = existing[seasonId].FirstOrDefault(r => string.Equals(r.Name, definition.Name, StringComparison.OrdinalIgnoreCase));
                var result = await SaveAsync(seasonId, definition, role, definition.PlacesFor(people), ct);
                if ((result?.Refusal ?? result?.Warning) is { } notice)
                    logger.LogWarning("Syncing role {Role} of camp season {SeasonId}: {Notice}", definition.Name, seasonId, notice);
            }
        }
    }

    /// <summary>Renames a catalogue role in every season, past ones too: its name is what ties it to the catalogue.</summary>
    public async Task RenameAsync(string from, string to, CancellationToken ct = default)
    {
        foreach (var role in (await ListBySeasonAsync(ct)).SelectMany(season => season)
            .Where(r => string.Equals(r.Name, from, StringComparison.OrdinalIgnoreCase)))
        {
            var result = await roleWrite.UpdateAsync(role.Id, InputOf(role) with { Name = to }, ct);
            if (result.Refusal is { } refusal)
                logger.LogWarning("Renaming role {Role} of camp season {SeasonId}: {Notice}", from, role.Owner.Id, refusal);
        }
    }

    private static RoleInput InputOf(RoleInfo role) => new(
        role.Name, role.CustomSlug, role.Description, role.SlotCount, role.Priorities, role.SortOrder, role.Period,
        role.EstimatedHours, role.IsPublic, role.IsCoordinator, role.PermissionKeys, role.GoogleGroupEmail);

    /// <summary>Null when there is nothing to change.</summary>
    private async Task<RoleResult?> SaveAsync(
        Guid seasonId, CampRoleDefinition definition, RoleInfo? role, int places, CancellationToken ct)
    {
        if (role is null && places == 0) return null;
        var slots = Math.Max(places, role is { Holders.Count: > 0 } ? role.Holders.Max(h => h.Slot) + 1 : 0);
        var needed = Math.Min(definition.MinimumRequired, places);
        List<SlotPriority> priorities =
            [.. Enumerable.Range(0, slots).Select(slot => slot < needed ? SlotPriority.Critical : SlotPriority.None)];

        if (role is null)
        {
            return await roleWrite.CreateAsync(CampSeasonOwner.Of(seasonId), new RoleInput(
                definition.Name, CustomSlug: null, definition.Description, slots, priorities, definition.SortOrder,
                RolePeriod.YearRound, EstimatedHours: null, IsPublic: true, IsCoordinator: false, PermissionKeys: []), ct);
        }

        if (role.SlotCount == slots && role.Priorities.SequenceEqual(priorities) && role.SortOrder == definition.SortOrder
            && string.Equals(role.Name, definition.Name, StringComparison.Ordinal)
            && string.Equals(role.Description ?? "", definition.Description ?? "", StringComparison.Ordinal))
        {
            return null;
        }

        return await roleWrite.UpdateAsync(role.Id, InputOf(role) with
        {
            Name = definition.Name,
            Description = definition.Description,
            SlotCount = slots,
            Priorities = priorities,
            SortOrder = definition.SortOrder,
        }, ct);
    }

    /// <summary>For someone leaving the season: takes them out of every role it has.</summary>
    public Task EndAsync(Guid campSeasonId, Guid userId, CancellationToken ct = default) =>
        roleWrite.RemoveAsync(CampSeasonOwner.Of(campSeasonId), userId, ct);

    /// <summary>For a camp being deleted: takes everyone out of every role it and its seasons have.</summary>
    public async Task EndAllAsync(Guid campId, IReadOnlyCollection<Guid> campSeasonIds, CancellationToken ct = default)
    {
        var owners = campSeasonIds.Select(CampSeasonOwner.Of).Append(CampOwner.Of(campId)).ToHashSet();
        var held = (await roles.GetRolesAsync(ct)).Where(r => owners.Contains(r.Owner))
            .SelectMany(r => r.Holders.Select(h => (r.Owner, h.UserId)));
        foreach (var (owner, userId) in held.Distinct())
            await roleWrite.RemoveAsync(owner, userId, ct);
    }
}
