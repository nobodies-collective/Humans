using Humans.Google.Contracts;
using Humans.Audit.Contracts;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Camps.Services;

internal sealed class CampRoleService(
    ICampRepository repo,
    CampLeads leads,
    CampSeasonRoles seasonRoles,
    ICampRoleCampAccess campAccess,
    CampCaller caller,
    IAuditLogService auditLog,
    IOptions<GoogleWorkspaceOptions> googleOptions,
    IClock clock) : ICampRoleService, ICampRoleSeeding, IGoogleGroupMembershipSource
{
    public async Task<CampAdminMutationResult> CreateDefinitionAsync(CampRoleDefinitionInput input, CancellationToken ct = default)
    {
        await caller.RequireCampsAdminAsync(ct);
        return await CreateDefinitionCoreAsync(input, ct);
    }

    private async Task<CampAdminMutationResult> CreateDefinitionCoreAsync(CampRoleDefinitionInput input, CancellationToken ct)
    {
        if (ValidateDefinitionInput(input) is { } error)
            return new(false, error);
        var slug = input.Slug.Trim().ToLowerInvariant();

        if (await repo.DefinitionNameExistsAsync(input.Name, excludingId: null, ct))
            return new(false, $"A camp role definition named '{input.Name}' already exists.");

        if (await repo.DefinitionSlugExistsAsync(slug, excludingId: null, ct))
            return new(false, $"A camp role definition with slug '{slug}' already exists.");

        var now = clock.GetCurrentInstant();
        var def = new CampRoleDefinition
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
            UpdatedAt = now,
        };

        ApplyDefinitionFields(def, input, slug);

        await repo.AddDefinitionAsync(def, ct); // SaveChangesAsync first
        await auditLog.LogAsync(
            CampsAuditActions.CampRoleDefinitionCreated,
            nameof(CampRoleDefinition),
            def.Id,
            $"Created camp role definition '{def.Name}'.");

        return new(true);
    }

    private static void ApplyDefinitionFields(CampRoleDefinition definition, CampRoleDefinitionInput input, string slug)
    {
        definition.Name = input.Name;
        definition.Slug = slug;
        definition.Description = input.Description;
        definition.SlotCount = input.SlotCount;
        definition.SizeSteps = input.SizeSteps.Count == 0 ? null : [.. input.SizeSteps.OrderBy(s => s.FromPeople)];
        definition.MinimumRequired = input.MinimumRequired;
        definition.SortOrder = input.SortOrder;
    }

    private static string? ValidateDefinitionInput(CampRoleDefinitionInput input)
    {
        var most = input.SizeSteps.Select(s => s.Places).Append(input.SlotCount).Max();
        if (input.MinimumRequired < 0 || input.MinimumRequired > most)
            return $"Minimum required must be between 0 and the most slots a camp can have ({most}).";
        if (string.IsNullOrWhiteSpace(input.Slug))
            return "Slug is required.";
        var normalized = input.Slug.Trim().ToLowerInvariant();
        if (!SlugHelper.IsValidKebabSlug(normalized))
            return "Slug must be kebab-case (lowercase letters, digits, and hyphens; no leading, trailing, or consecutive hyphens; max 60 chars).";
        // "create" would route to CampAdminController.CreateRole instead of RolesDrillDown.
        return string.Equals(normalized, "create", StringComparison.Ordinal)
            ? "\"create\" is reserved and cannot be used as a camp role slug." : null;
    }

    public async Task<UpdateCampRoleDefinitionResult> UpdateDefinitionAsync(Guid id, CampRoleDefinitionInput input, CancellationToken ct = default)
    {
        await caller.RequireCampsAdminAsync(ct);
        if (ValidateDefinitionInput(input) is { } error)
            return UpdateCampRoleDefinitionResult.Rejected(error);
        var slug = input.Slug.Trim().ToLowerInvariant();

        var existing = await repo.GetDefinitionByIdAsync(id, ct);
        if (existing is null) return UpdateCampRoleDefinitionResult.NotFound;

        // Special role definitions (Camp Lead, Workshop Lead) are immutable except
        // for SlotCount, SizeSteps + Description.
        if (existing.SpecialRole != CampSpecialRole.None)
        {
            if (!string.Equals(existing.Name, input.Name, StringComparison.Ordinal)
                || !string.Equals(existing.Slug, slug, StringComparison.Ordinal)
                || existing.SortOrder != input.SortOrder
                || existing.MinimumRequired != input.MinimumRequired)
            {
                return UpdateCampRoleDefinitionResult.Rejected(
                    $"Camp role '{existing.Name}' is a system role; only its slots and Description can be changed.");
            }
        }

        if (await repo.DefinitionNameExistsAsync(input.Name, excludingId: id, ct))
            return UpdateCampRoleDefinitionResult.Rejected($"A camp role definition named '{input.Name}' already exists.");

        if (await repo.DefinitionSlugExistsAsync(slug, excludingId: id, ct))
            return UpdateCampRoleDefinitionResult.Rejected($"A camp role definition with slug '{slug}' already exists.");

        var now = clock.GetCurrentInstant();
        var updated = await repo.UpdateDefinitionAsync(id, def =>
        {
            ApplyDefinitionFields(def, input, slug);
            def.UpdatedAt = now;
        }, ct);

        if (!updated) return UpdateCampRoleDefinitionResult.NotFound;

        await auditLog.LogAsync(
            CampsAuditActions.CampRoleDefinitionUpdated,
            nameof(CampRoleDefinition),
            id,
            $"Updated camp role definition '{input.Name}'.");

        return UpdateCampRoleDefinitionResult.Updated(input.Name);
    }

    public async Task<bool> DeactivateDefinitionAsync(Guid id, CancellationToken ct = default)
    {
        await caller.RequireCampsAdminAsync(ct);
        var existing = await repo.GetDefinitionByIdAsync(id, ct);
        if (existing is null) return false;
        if (existing.SpecialRole != CampSpecialRole.None)
        {
            throw new InvalidOperationException(
                $"Camp role '{existing.Name}' is a system role and cannot be deactivated.");
        }

        var now = clock.GetCurrentInstant();
        var updated = await repo.UpdateDefinitionAsync(id, def =>
        {
            if (def.DeactivatedAt is null)
                def.DeactivatedAt = now;
            def.UpdatedAt = now;
        }, ct);
        if (!updated) return false;

        await auditLog.LogAsync(
            CampsAuditActions.CampRoleDefinitionDeactivated,
            nameof(CampRoleDefinition), id,
            "Deactivated camp role definition.");
        return true;
    }

    public async Task<bool> ReactivateDefinitionAsync(Guid id, CancellationToken ct = default)
    {
        await caller.RequireCampsAdminAsync(ct);
        var now = clock.GetCurrentInstant();
        var updated = await repo.UpdateDefinitionAsync(id, def =>
        {
            def.DeactivatedAt = null;
            def.UpdatedAt = now;
        }, ct);
        if (!updated) return false;

        await auditLog.LogAsync(
            CampsAuditActions.CampRoleDefinitionReactivated,
            nameof(CampRoleDefinition), id,
            "Reactivated camp role definition.");
        return true;
    }

    public async Task<bool> UnassignAsync(Guid assignmentId, CancellationToken ct = default)
    {
        var assignment = await repo.GetAssignmentByIdAsync(assignmentId, ct);
        if (assignment is null) return false;
        await caller.RequireSeasonManagerAsync(assignment.CampSeasonId, ct);
        if (assignment.Definition.SpecialRole == CampSpecialRole.Lead)
            return await leads.EndOnSeasonsAsync(assignment.CampSeason.CampId, assignment.CampMember.UserId, ct);

        var deleted = await repo.DeleteAssignmentAsync(assignmentId, ct);
        if (!deleted) return false;

        await auditLog.LogAsync(
            CampsAuditActions.CampRoleUnassigned,
            nameof(CampRoleAssignment),
            assignmentId,
            "Unassigned camp role.",
            targetId: assignment.CampMemberId,
            targetType: nameof(CampMember));

        return true;
    }

    public async Task<int> SeedSystemRolesAsync(CancellationToken ct = default)
    {
        await caller.RequireCampsAdminAsync(ct);
        return await SeedSystemRolesCoreAsync(ct);
    }

    private async Task<int> SeedSystemRolesCoreAsync(CancellationToken ct)
    {
        var now = clock.GetCurrentInstant();

        // Idempotent seed across every non-None CampSpecialRole value. The
        // enum is the source of truth — adding a new value automatically picks
        // it up on the next seed-button click.
        var definitionsCreated = 0;
        foreach (var specialRole in Enum.GetValues<CampSpecialRole>())
        {
            if (specialRole == CampSpecialRole.None) continue;
            var (name, slug, sortOrder, slotCount, minimumRequired, description) = specialRole switch
            {
                CampSpecialRole.Lead => (
                    CampSystemRoles.CampLeadName,
                    CampSystemRoles.CampLeadSlug,
                    CampSystemRoles.CampLeadSortOrder,
                    CampSystemRoles.CampLeadSlotCount,
                    CampSystemRoles.CampLeadMinimumRequired,
                    "Authorizes camp-management actions (Edit, members, roles, leads) and camp-event submission. Sort-to-top of the camp's Roles panel."),
                CampSpecialRole.Workshop => (
                    CampSystemRoles.WorkshopLeadName,
                    CampSystemRoles.WorkshopLeadSlug,
                    CampSystemRoles.WorkshopLeadSortOrder,
                    CampSystemRoles.WorkshopLeadSlotCount,
                    CampSystemRoles.WorkshopLeadMinimumRequired,
                    "Authorizes camp-event submission alongside Camp Lead. Does not grant general camp-management authority."),
                _ => throw new InvalidOperationException($"No seed defaults for special role '{specialRole}'."),
            };

            if (await repo.GetSpecialDefinitionAsync(specialRole, ct) is null)
            {
                var definition = new CampRoleDefinition
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    Slug = slug,
                    Description = description,
                    SlotCount = slotCount,
                    MinimumRequired = minimumRequired,
                    SortOrder = sortOrder,
                    SpecialRole = specialRole,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                await repo.AddDefinitionAsync(definition, ct);
                await auditLog.LogAsync(
                    CampsAuditActions.CampRoleDefinitionCreated,
                    nameof(CampRoleDefinition),
                    definition.Id,
                    $"Seeded system camp role '{name}'.");
                definitionsCreated++;
            }
        }

        return definitionsCreated;
    }

    // Leaf carve: the camp-role verbs the dev seeders drive (see ICampRoleSeeding).

    /// <inheritdoc />
    async Task<IReadOnlyList<CampRoleDefinitionSeedInfo>> ICampRoleSeeding.ListDefinitionsForSeedAsync(
        bool includeDeactivated, CancellationToken cancellationToken)
    {
        var definitions = await ListDefinitionsAsync(includeDeactivated, cancellationToken);
        return [.. definitions.Select(d => new CampRoleDefinitionSeedInfo(d.Name))];
    }

    /// <inheritdoc />
    async Task ICampRoleSeeding.CreateDefinitionForSeedAsync(
        string name, string slug, string? description, int slotCount, int minimumRequired,
        int sortOrder, Guid actorUserId, CancellationToken cancellationToken)
    {
        var result = await CreateDefinitionCoreAsync(
            new CampRoleDefinitionInput(name, slug, description, slotCount, minimumRequired, sortOrder), cancellationToken);
        if (!result.Succeeded) throw new InvalidOperationException(result.ErrorMessage);
    }

    /// <inheritdoc />
    Task<int> ICampRoleSeeding.SeedSystemRolesAsync(Guid actorUserId, CancellationToken cancellationToken) =>
        SeedSystemRolesCoreAsync(cancellationToken);

    /// <inheritdoc />
    async Task<Guid?> ICampRoleSeeding.GetDefinitionIdBySlugAsync(string slug, CancellationToken cancellationToken) =>
        (await GetDefinitionBySlugAsync(slug, cancellationToken))?.Id;

    public async Task<IReadOnlyList<CampRoleDefinitionInfo>> ListDefinitionsAsync(bool includeDeactivated, CancellationToken ct = default)
    {
        var definitions = await repo.ListDefinitionsAsync(includeDeactivated, ct);
        return [.. definitions.Select(CreateCampRoleDefinitionInfo)];
    }

    public async Task<CampRoleDefinitionInfo?> GetDefinitionByIdAsync(Guid id, CancellationToken ct = default)
    {
        var definition = await repo.GetDefinitionByIdAsync(id, ct);
        return definition is null ? null : CreateCampRoleDefinitionInfo(definition);
    }

    public async Task<CampRoleDefinitionInfo?> GetDefinitionBySlugAsync(string slug, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        var definition = await repo.GetDefinitionBySlugAsync(slug.Trim(), ct);
        return definition is null ? null : CreateCampRoleDefinitionInfo(definition);
    }

    private static CampRoleDefinitionInfo CreateCampRoleDefinitionInfo(CampRoleDefinition definition) =>
        new(
            definition.Id,
            definition.Name,
            definition.Slug,
            definition.Description,
            definition.SlotCount,
            definition.MinimumRequired,
            definition.SortOrder,
            definition.DeactivatedAt)
        {
            SizeSteps = definition.SizeSteps ?? [],
        };

    public async Task<CampRolesPanelData> BuildPanelAsync(Guid campSeasonId, CancellationToken ct = default)
    {
        if (await repo.GetSeasonByIdAsync(campSeasonId, ct) is not { } season) return new([]);
        var held = (await seasonRoles.GetHoldersAsync([season.EventSettingsId], ct))
            .Where(h => h.CampSeasonId == campSeasonId && h.AssignmentId is not null);
        return new([.. held.GroupBy(h => h.Definition.Id).Select(role => new CampRolesPanelRow(
            role.First().Definition, [.. role.Select(h => new CampRolesPanelSlot(h.AssignmentId!.Value, h.UserId))]))]);
    }

    public async Task<CampRoleAssignmentInfo?> GetAssignmentByIdAsync(Guid assignmentId, CancellationToken ct = default)
    {
        var assignment = await repo.GetAssignmentByIdAsync(assignmentId, ct);
        return assignment is null ? null : new CampRoleAssignmentInfo(assignment.CampSeason.CampId);
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<CampDirectoryRoleSummary>>>
        GetDirectoryRoleSummariesAsync(Guid eventSettingsId, CancellationToken ct = default)
    {
        var definitions = await repo.ListDefinitionsAsync(includeDeactivated: false, ct);
        var targetEvent = await FindEventAsync(eventSettingsId, ct);
        if (!definitions.Any() || targetEvent is null)
            return new Dictionary<Guid, IReadOnlyList<CampDirectoryRoleSummary>>();

        var seasons = await campAccess.GetCampSeasonsForComplianceAsync(eventSettingsId, ct);
        var holders = (await seasonRoles.GetHoldersAsync([eventSettingsId], ct)).ToLookup(h => (h.CampSeasonId, h.Definition.Id));
        var leadSlots = await leads.GetSlotCountsAsync(ct);
        var slots = await seasonRoles.GetSlotCountsAsync(ct);

        return seasons.ToDictionary(
            season => season.CampSeasonId,
            season => (IReadOnlyList<CampDirectoryRoleSummary>)[.. definitions
                .Select(def => new CampDirectoryRoleSummary(
                    def.Name,
                    holders[(season.CampSeasonId, def.Id)].Count(),
                    def.SpecialRole == CampSpecialRole.Lead
                        ? leadSlots.GetValueOrDefault(season.CampId, def.SlotCount)
                        : slots.GetValueOrDefault((season.CampSeasonId, def.Name.ToUpperInvariant()), def.PlacesFor(season.TargetMemberCount)))
                { SortOrder = def.SortOrder })
                .Where(role => role.SlotCount > 0 || role.Filled > 0)]);
    }

    public async Task<CampComplianceMatrixData?> BuildComplianceMatrixAsync(Guid eventSettingsId, CancellationToken ct = default)
    {
        var targetEvent = await FindEventAsync(eventSettingsId, ct);
        if (targetEvent is null) return null;

        var definitions = await repo.ListDefinitionsAsync(includeDeactivated: false, ct);

        var seasons = await campAccess.GetCampSeasonsForComplianceAsync(eventSettingsId, ct);
        // Joined by definition id, so a renamed role cannot empty the matrix.
        var holders = (await seasonRoles.GetHoldersAsync([eventSettingsId], ct)).ToLookup(h => (h.CampSeasonId, h.Definition.Id));

        var rows = seasons
            .Where(s => s.Status is CampSeasonStatus.Active or CampSeasonStatus.Full)
            .Select(s => new CampComplianceMatrixRow(
                s.CampName,
                s.CampSlug,
                s.JoinedMemberCount ?? 0,
                s.TargetMemberCount,
                [.. definitions.Select(def => new CampComplianceMatrixCell(
                    [.. holders[(s.CampSeasonId, def.Id)].Select(h => h.UserId)],
                    Math.Min(def.MinimumRequired, def.PlacesFor(s.TargetMemberCount))))]))
            .ToList();

        return new CampComplianceMatrixData(targetEvent, [.. definitions.Select(CreateCampRoleDefinitionInfo)], rows);
    }

    private async Task<CampEventRegistration?> FindEventAsync(Guid eventSettingsId, CancellationToken ct) =>
        (await campAccess.GetSettingsAsync(ct)).Events.FirstOrDefault(e => e.EventSettingsId == eventSettingsId);

    public async Task<IReadOnlyList<CampSpecialRole>> GetMissingSpecialRolesAsync(CancellationToken ct = default)
    {
        var existing = await repo.GetExistingSpecialRolesAsync(ct);
        var existingSet = new HashSet<CampSpecialRole>(existing);
        return [.. Enum.GetValues<CampSpecialRole>().Where(r => r != CampSpecialRole.None && !existingSet.Contains(r))];
    }

    public async Task<CampRoleDrillDownData?> BuildDrillDownAsync(Guid roleDefinitionId, Guid eventSettingsId, CancellationToken ct = default)
    {
        var def = await repo.GetDefinitionByIdAsync(roleDefinitionId, ct);
        var targetEvent = await FindEventAsync(eventSettingsId, ct);
        if (def is null || targetEvent is null) return null;

        var seasons = await campAccess.GetCampSeasonsForComplianceAsync(eventSettingsId, ct);
        var holders = (await seasonRoles.GetHoldersAsync([eventSettingsId], ct))
            .Where(h => h.Definition.Id == def.Id)
            .ToLookup(h => h.CampSeasonId);

        var rows = seasons
            .Select(s => new CampRoleDrillDownCampRow(
                s.CampName, s.CampSlug,
                [.. holders[s.CampSeasonId].Select(h => h.UserId)]))
            .ToList();

        var info = CreateCampRoleDefinitionInfo(def);
        // Empty Slug => no Google Group (admin hasn't assigned a slug yet).
        var groupEmail = string.IsNullOrWhiteSpace(info.Slug)
            ? null
            : BuildGroupKey(targetEvent.Year, info.Slug);
        return new CampRoleDrillDownData(info, targetEvent, groupEmail, rows);
    }

    public async Task<Dictionary<string, Guid[]>> GetExpectedAsync(
        string? groupKey = null,
        CancellationToken ct = default)
    {
        var requestedKey = string.IsNullOrWhiteSpace(groupKey) ? null : groupKey.Trim();

        // In scope: the active event and every event open for registration, the ones users can currently work
        // with in the UI.
        var settings = await campAccess.GetSettingsAsync(ct);
        var inScopeEvents = settings.Events
            .Where(e => e.RegistrationOpen || e.EventSettingsId == settings.ActiveEventSettingsId)
            .ToList();

        // Empty Slug => the definition does not get a Google Group and is not
        // listed in expected claims. Admins set the slug via the role-edit form
        // when they want a group for this role.
        var activeDefs = (await repo.ListDefinitionsAsync(includeDeactivated: false, ct))
            .Where(d => !string.IsNullOrWhiteSpace(d.Slug))
            .ToList();
        if (activeDefs.Count == 0)
            return new Dictionary<string, Guid[]>(StringComparer.OrdinalIgnoreCase);

        var holdersByEvent = (await seasonRoles.GetHoldersAsync([.. inScopeEvents.Select(e => e.EventSettingsId)], ct))
            .ToLookup(h => h.EventSettingsId);

        var result = new Dictionary<string, Guid[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var def in activeDefs)
        {
            foreach (var inScopeEvent in inScopeEvents)
            {
                var key = BuildGroupKey(inScopeEvent.Year, def.Slug);
                if (requestedKey is not null
                    && !string.Equals(key, requestedKey, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // For non-Lead roles: any camp that has a lead but no direct
                // assignee for this role contributes its lead(s) as a stand-in.
                var userIds = holdersByEvent[inScopeEvent.EventSettingsId]
                    .GroupBy(h => h.CampSeasonId)
                    .SelectMany(season =>
                    {
                        var direct = season.Where(h => h.Definition.Id == def.Id).ToList();
                        return direct.Count > 0
                            ? direct
                            : season.Where(h => h.Definition.SpecialRole == CampSpecialRole.Lead);
                    })
                    .Select(h => h.UserId);

                // The address carries the event's year, so events of one year share the group.
                result[key] = [.. result.GetValueOrDefault(key, []).Concat(userIds).Distinct()];
            }
        }

        return result;
    }

    public string BuildGroupKey(int year, string slug) =>
        $"barrios-{year}-{slug}@{googleOptions.Value.Domain}";
}
