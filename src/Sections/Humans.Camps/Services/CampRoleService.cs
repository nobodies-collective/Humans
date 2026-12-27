using System.Globalization;
using System.Resources;
using Humans.Google.Contracts;
using Humans.Audit.Contracts;
using Humans.Notifications.Contracts;
using Humans.Users.Contracts;
using Microsoft.Extensions.Options;
using NodaTime;

namespace Humans.Camps.Services;

internal sealed class CampRoleService(
    ICampRepository repo,
    ICampRoleCampAccess campAccess,
    CampCaller caller,
    IUserService userService,
    IAuditLogService auditLog,
    INotificationEmitter notificationEmitter,
    IOptions<GoogleWorkspaceOptions> googleOptions,
    IClock clock,
    ILogger<CampRoleService> logger) : ICampRoleService, ICampRoleAssignment, ICampRoleSeeding, IGoogleGroupMembershipSource
{
    private static readonly ResourceManager NoticeResources = new(typeof(CampsResource));

    public async Task<CampAdminMutationResult> CreateDefinitionAsync(CampRoleDefinitionInput input, CancellationToken ct = default) =>
        await CreateDefinitionCoreAsync(input, await caller.RequireCampsAdminAsync(ct), ct);

    private async Task<CampAdminMutationResult> CreateDefinitionCoreAsync(CampRoleDefinitionInput input, Guid actorUserId, CancellationToken ct)
    {
        if (ValidateDefinitionInput(input.SlotCount, input.MinimumRequired, input.Slug) is { } error)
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
            $"Created camp role definition '{def.Name}'.",
            actorUserId);

        return new(true);
    }

    private static void ApplyDefinitionFields(CampRoleDefinition definition, CampRoleDefinitionInput input, string slug)
    {
        definition.Name = input.Name;
        definition.Slug = slug;
        definition.Description = input.Description;
        definition.SlotCount = input.SlotCount;
        definition.MinimumRequired = input.MinimumRequired;
        definition.SortOrder = input.SortOrder;
    }

    private static string? ValidateDefinitionInput(int slotCount, int minimumRequired, string slug)
    {
        if (minimumRequired < 0 || minimumRequired > slotCount)
            return $"MinimumRequired must satisfy 0 ≤ MinimumRequired ≤ SlotCount (got SlotCount={slotCount}, MinimumRequired={minimumRequired}).";
        if (string.IsNullOrWhiteSpace(slug))
            return "Slug is required.";
        var normalized = slug.Trim().ToLowerInvariant();
        if (!SlugHelper.IsValidKebabSlug(normalized))
            return "Slug must be kebab-case (lowercase letters, digits, and hyphens; no leading, trailing, or consecutive hyphens; max 60 chars).";
        // "create" would route to CampAdminController.CreateRole instead of RolesDrillDown.
        return string.Equals(normalized, "create", StringComparison.Ordinal)
            ? "\"create\" is reserved and cannot be used as a camp role slug." : null;
    }

    public async Task<UpdateCampRoleDefinitionResult> UpdateDefinitionAsync(Guid id, CampRoleDefinitionInput input, CancellationToken ct = default)
    {
        await caller.RequireCampsAdminAsync(ct);
        if (ValidateDefinitionInput(input.SlotCount, input.MinimumRequired, input.Slug) is { } error)
            return UpdateCampRoleDefinitionResult.Rejected(error);
        var slug = input.Slug.Trim().ToLowerInvariant();

        var existing = await repo.GetDefinitionByIdAsync(id, ct);
        if (existing is null) return UpdateCampRoleDefinitionResult.NotFound;

        // Special role definitions (Camp Lead, Workshop Lead) are immutable except
        // for SlotCount + Description.
        if (existing.SpecialRole != CampSpecialRole.None)
        {
            if (!string.Equals(existing.Name, input.Name, StringComparison.Ordinal)
                || !string.Equals(existing.Slug, slug, StringComparison.Ordinal)
                || existing.SortOrder != input.SortOrder
                || existing.MinimumRequired != input.MinimumRequired)
            {
                return UpdateCampRoleDefinitionResult.Rejected(
                    $"Camp role '{existing.Name}' is a system role; only SlotCount and Description can be changed.");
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

    public async Task<AssignCampRoleOutcome> AssignAsync(
        Guid campSeasonId, Guid roleDefinitionId, Guid campMemberId, CancellationToken ct = default,
        Guid? addUserId = null) =>
        await AssignCoreAsync(
            campSeasonId, roleDefinitionId, campMemberId, await caller.RequireSeasonManagerAsync(campSeasonId, ct), ct, addUserId);

    Task<AssignCampRoleOutcome> ICampRoleAssignment.AssignAsync(
        Guid campSeasonId, Guid roleDefinitionId, Guid campMemberId, Guid actorUserId, CancellationToken ct, Guid? addUserId) =>
        AssignCoreAsync(campSeasonId, roleDefinitionId, campMemberId, actorUserId, ct, addUserId);

    private async Task<AssignCampRoleOutcome> AssignCoreAsync(
        Guid campSeasonId, Guid roleDefinitionId, Guid campMemberId, Guid actorUserId, CancellationToken ct = default,
        Guid? addUserId = null)
    {
        var def = await repo.GetDefinitionByIdAsync(roleDefinitionId, ct);
        if (def is null) return AssignCampRoleOutcome.RoleNotFound;
        if (def.DeactivatedAt is not null) return AssignCampRoleOutcome.RoleDeactivated;

        CampMemberLookup? memberLookup;
        if (addUserId is { } requestedUserId)
        {
            var user = await userService.GetUserInfoAsync(requestedUserId, ct);
            if (user is null) return AssignCampRoleOutcome.MemberNotFound;
            addUserId = user.Id;
            var member = (await repo.GetAllMembershipsForUserAsync(user.Id, ct))
                .FirstOrDefault(m => m.CampSeasonId == campSeasonId && m.Status != CampMemberStatus.Removed);
            campMemberId = member?.Id ?? Guid.Empty;
            memberLookup = new CampMemberLookup(campSeasonId, user.Id, CampMemberStatus.Active);
        }
        else
        {
            memberLookup = await campAccess.GetCampMemberStatusAsync(campMemberId, ct);
            if (memberLookup is null) return AssignCampRoleOutcome.MemberNotFound;
            if (memberLookup.CampSeasonId != campSeasonId) return AssignCampRoleOutcome.MemberSeasonMismatch;
            if (memberLookup.Status != CampMemberStatus.Active) return AssignCampRoleOutcome.MemberNotActive;
        }

        var now = clock.GetCurrentInstant();
        if (def.SpecialRole == CampSpecialRole.Lead)
            return await AssignLeadAsync(def, campSeasonId, memberLookup.UserId, addUserId is not null, actorUserId, now, ct);

        if (campMemberId != Guid.Empty && await repo.AssignmentExistsAsync(campSeasonId, roleDefinitionId, campMemberId, ct))
            return AssignCampRoleOutcome.AlreadyHoldsRole;

        var existingCount = await repo.CountRoleAssignmentsAsync(campSeasonId, roleDefinitionId, ct);
        if (existingCount >= def.SlotCount)
            return AssignCampRoleOutcome.SlotCapReached;

        var assignment = new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = campSeasonId,
            CampRoleDefinitionId = roleDefinitionId,
            CampMemberId = campMemberId,
            AssignedAt = now,
            AssignedByUserId = actorUserId,
        };

        var (inserted, membership) = await repo.AddAssignmentAsync(assignment, ct, addUserId);
        if (!inserted)
        {
            // Repo translated the unique-index race.
            return AssignCampRoleOutcome.AlreadyHoldsRole;
        }

        campMemberId = membership?.MemberId ?? campMemberId;
        await AuditAddedMemberAsync(membership, memberLookup.UserId, actorUserId);
        await auditLog.LogAsync(
            CampsAuditActions.CampRoleAssigned,
            nameof(CampRoleAssignment),
            assignment.Id,
            $"Assigned role '{def.Name}' to member.",
            actorUserId,
            targetId: campMemberId, targetType: nameof(CampMember));

        await NotifyAssignedAsync(def, assignment.Id, memberLookup.UserId);
        return AssignCampRoleOutcome.Assigned;
    }

    /// <summary>A lead is the camp's, in every season; the season is only where they become a member.</summary>
    private async Task<AssignCampRoleOutcome> AssignLeadAsync(
        CampRoleDefinition def, Guid campSeasonId, Guid userId, bool addMember, Guid actorUserId, Instant now, CancellationToken ct)
    {
        var season = await repo.GetSeasonByIdAsync(campSeasonId, ct);
        if (season is null) return AssignCampRoleOutcome.MemberNotFound;

        var leads = (await repo.GetLeadsAsync(ct)).Where(l => l.CampId == season.CampId).ToList();
        if (leads.Exists(l => l.UserId == userId)) return AssignCampRoleOutcome.AlreadyHoldsRole;
        if (leads.Count >= def.SlotCount) return AssignCampRoleOutcome.SlotCapReached;

        var lead = new CampLead
        {
            Id = Guid.NewGuid(),
            CampId = season.CampId,
            UserId = userId,
            AssignedAt = now,
            AssignedByUserId = actorUserId,
        };
        var (assigned, membership) = await repo.AddLeadAsync(lead, addMember ? campSeasonId : null, ct);
        if (!assigned) return AssignCampRoleOutcome.AlreadyHoldsRole;

        await AuditAddedMemberAsync(membership, userId, actorUserId);
        await auditLog.LogAsync(
            CampsAuditActions.CampRoleAssigned, nameof(CampLead), lead.Id,
            $"Assigned role '{def.Name}' to member.", actorUserId,
            targetId: userId, targetType: AuditSubjectTypes.User);
        await NotifyAssignedAsync(def, lead.Id, userId);
        return AssignCampRoleOutcome.Assigned;
    }

    private async Task AuditAddedMemberAsync(CampMemberInsertResult? membership, Guid userId, Guid actorUserId)
    {
        if (membership is not { Outcome: CampMemberInsertOutcome.Created }) return;
        await auditLog.LogAsync(
            CampsAuditActions.CampMemberAddedByLead, nameof(CampMember), membership.MemberId,
            "Lead added human as active camp member.", actorUserId,
            targetId: userId, targetType: AuditSubjectTypes.User);
    }

    /// <summary>The role is committed by now, so request cancellation must not skip its notification.</summary>
    private async Task NotifyAssignedAsync(CampRoleDefinition def, Guid assignmentId, Guid userId)
    {
        try
        {
            var recipientId = userId;
            var culture = CultureInfo.GetCultureInfo("en");
            try
            {
                var person = await userService.GetUserInfoAsync(userId, CancellationToken.None);
                recipientId = person?.Id ?? userId;
                var language = person?.PreferredLanguage;
                culture = CultureInfo.GetCultureInfo(language.IsSupportedCultureCode() ? language! : "en");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to resolve role notification language for user {UserId}; using English", userId);
            }

            await notificationEmitter.SendAsync(
                source: CampsNotificationSources.CampRoleAssigned,
                notificationClass: NotificationClass.Informational,
                priority: NotificationPriority.Normal,
                title: string.Format(culture, NoticeResources.GetString("Camps_Notification_RoleAssigned", culture)!, def.Name),
                recipientUserIds: [recipientId],
                cancellationToken: CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Notification failed for CampRoleAssigned (assignment {AssignmentId}).", assignmentId);
        }
    }

    public async Task<bool> UnassignAsync(Guid assignmentId, CancellationToken ct = default)
    {
        if (await FindLeadAsync(assignmentId, ct) is { } lead)
        {
            await caller.RequireCampManagerAsync(lead.CampId, ct);
            if (!await repo.DeleteLeadAsync(lead.CampId, lead.UserId, ct)) return false;
            await auditLog.LogAsync(
                CampsAuditActions.CampRoleUnassigned, nameof(CampLead), lead.Id, "Unassigned camp role.",
                targetId: lead.UserId, targetType: AuditSubjectTypes.User);
            return true;
        }

        var assignment = await repo.GetAssignmentByIdAsync(assignmentId, ct);
        if (assignment is null) return false;
        await caller.RequireSeasonManagerAsync(assignment.CampSeasonId, ct);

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

    private async Task<CampLead?> FindLeadAsync(Guid id, CancellationToken ct) =>
        (await repo.GetLeadsAsync(ct)).FirstOrDefault(l => l.Id == id);

    public async Task<int> SeedSystemRolesAsync(CancellationToken ct = default) =>
        await SeedSystemRolesCoreAsync(await caller.RequireCampsAdminAsync(ct), ct);

    private async Task<int> SeedSystemRolesCoreAsync(Guid actorUserId, CancellationToken ct)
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
                    $"Seeded system camp role '{name}'.",
                    actorUserId);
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
            new CampRoleDefinitionInput(name, slug, description, slotCount, minimumRequired, sortOrder),
            actorUserId, cancellationToken);
        if (!result.Succeeded) throw new InvalidOperationException(result.ErrorMessage);
    }

    /// <inheritdoc />
    Task<int> ICampRoleSeeding.SeedSystemRolesAsync(Guid actorUserId, CancellationToken cancellationToken) =>
        SeedSystemRolesCoreAsync(actorUserId, cancellationToken);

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
            definition.DeactivatedAt);

    public async Task<CampRolesPanelData> BuildPanelAsync(Guid campSeasonId, CancellationToken ct = default)
    {
        var definitions = await repo.ListDefinitionsAsync(includeDeactivated: false, ct);
        var season = await repo.GetSeasonByIdAsync(campSeasonId, ct);
        var holders = season is null
            ? []
            : (await repo.GetRoleHoldersAsync([season.EventSettingsId], ct)).Where(h => h.CampSeasonId == campSeasonId).ToList();

        var rows = definitions.Select(def =>
        {
            var filled = holders.Where(h => h.Definition.Id == def.Id)
                .Select(h => new CampRolesPanelSlot(h.Id, h.UserId) { AssignedAt = h.AssignedAt }).ToList();

            var current = filled.Count;
            var empty = Math.Max(0, def.SlotCount - current);
            var overCapacity = current > def.SlotCount;

            return new CampRolesPanelRow(def, filled, empty, overCapacity, current);
        }).ToList();

        return new CampRolesPanelData(rows);
    }

    public async Task<CampRoleAssignmentInfo?> GetAssignmentByIdAsync(Guid assignmentId, CancellationToken ct = default)
    {
        if (await FindLeadAsync(assignmentId, ct) is { } lead)
            return new CampRoleAssignmentInfo(lead.CampId);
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

        // Same shape as BuildComplianceMatrixAsync but over all active definitions,
        // with SlotCount as the denominator.
        var seasons = await campAccess.GetCampSeasonsForComplianceAsync(eventSettingsId, ct);
        var holders = (await repo.GetRoleHoldersAsync([eventSettingsId], ct)).ToLookup(h => (h.CampSeasonId, h.Definition.Id));

        return seasons.ToDictionary(
            season => season.CampSeasonId,
            season => (IReadOnlyList<CampDirectoryRoleSummary>)[.. definitions
                .Select(def => new CampDirectoryRoleSummary(
                    def.Name,
                    holders[(season.CampSeasonId, def.Id)].Count(),
                    def.SlotCount)
                { SortOrder = def.SortOrder })]);
    }

    public async Task<CampComplianceMatrixData?> BuildComplianceMatrixAsync(Guid eventSettingsId, CancellationToken ct = default)
    {
        var targetEvent = await FindEventAsync(eventSettingsId, ct);
        if (targetEvent is null) return null;

        var definitions = (await repo.ListDefinitionsAsync(includeDeactivated: false, ct))
            .Select(CreateCampRoleDefinitionInfo)
            .ToList();

        var seasons = await campAccess.GetCampSeasonsForComplianceAsync(eventSettingsId, ct);
        // Joined by definition id, so a renamed role cannot empty the matrix.
        var holders = (await repo.GetRoleHoldersAsync([eventSettingsId], ct)).ToLookup(h => (h.CampSeasonId, h.Definition.Id));

        var rows = seasons
            .Where(s => s.Status is CampSeasonStatus.Active or CampSeasonStatus.Full)
            .Select(s => new CampComplianceMatrixRow(
                s.CampName,
                s.CampSlug,
                s.JoinedMemberCount ?? 0,
                s.TargetMemberCount,
                [.. definitions.Select(def =>
                    (IReadOnlyList<Guid>)[.. holders[(s.CampSeasonId, def.Id)].Select(h => h.UserId).Distinct()])]))
            .ToList();

        return new CampComplianceMatrixData(targetEvent, definitions, rows);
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
        var holders = (await repo.GetRoleHoldersAsync([eventSettingsId], ct))
            .Where(h => h.Definition.Id == def.Id)
            .ToLookup(h => h.CampSeasonId);

        var rows = seasons
            .Select(s => new CampRoleDrillDownCampRow(
                s.CampName, s.CampSlug,
                [.. holders[s.CampSeasonId].Select(h => new CampRoleDrillDownAssignee(h.UserId, h.AssignedAt))]))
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

        var holdersByEvent = (await repo.GetRoleHoldersAsync([.. inScopeEvents.Select(e => e.EventSettingsId)], ct))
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
