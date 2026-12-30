using Humans.Base.Enums;
using Humans.Camps.Authorization;
using Humans.Permissions.Contracts;
using Humans.Roles.Contracts;
using Humans.Settings.Contracts;
using Humans.Teams.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using NodaTime;
using Humans.EarlyEntry.Contracts;
using Humans.Gdpr.Contracts;
using Humans.Users.Contracts;

namespace Humans.Camps.Services;

/// <summary>
/// Event-keyed reads are filtered snapshots, not separate cache entries. Who holds which role is not cached: that
/// comes from Roles, added to each read. Also carries <see cref="ICampRoleService"/>
/// and <see cref="IUserDataContributor"/>: role writes and GDPR erasure change rows the projection serves.
/// </summary>
internal sealed class CachingCampService(
    IServiceScopeFactory scopeFactory,
    ILogger<CachingCampService> logger,
    IStringLocalizer<CampsResource> localizer) : TrackedCache<Guid, CampInfo>("Camp.CampInfo", warmOnStartup: true, logger),
    ICampManagement, ICampLeadDirectory, ICampSeeding, ICampRoleCampAccess, IUserMerge, ICampRoleService, IUserDataContributor,
    IEventSettingsChangeListener, IOwnerKind, IRoleOwner, IPermissionSource, IEntityNameContributor
{
    /// <summary>DI key for the undecorated inner <see cref="ICampManagement"/>.</summary>
    public const string InnerServiceKey = "camp-inner";

    private readonly SemaphoreSlim _settingsLock = new(1, 1);
    private CampSettingsInfo? _settings;
    private int _settingsVersion;
    string IOwnerKind.Kind => CampOwner.Kind;

    public long Version => Generation;

    string IRoleOwner.Kind => CampOwner.Kind;

    public async Task<IReadOnlyList<OwnerNode>> GetOwnersAsync(CancellationToken ct = default) =>
        [.. (await GetCachedCampsAsync(ct)).Select(camp => new OwnerNode(camp.Id, ParentId: null, IsActive: true, IsSystem: false))];

    /// <summary>A role on the camp makes them a member of its latest season.</summary>
    public async Task<string?> EnsureMemberAsync(Guid ownerId, Guid userId, Guid actorUserId, CancellationToken ct = default)
    {
        if ((await GetCachedCampsAsync(ct)).FirstOrDefault(c => c.Id == ownerId) is not { } camp)
            return localizer["Camps_Flash_CampNotFound"].Value;
        if (camp.Active is not { } season)
            return localizer["Camps_Flash_NoActiveSeason"].Value;
        if (season.ActiveMembers.Any(m => m.UserId == userId))
            return null;

        return await EnsureActiveCampMemberAsync(season.Id, userId, actorUserId, ct) is null
            ? localizer["Camps_Flash_RoleMemberNotFound"].Value
            : null;
    }

    /// <summary>A camp's leads add and remove leads themselves, as does Camps Admin on every camp.</summary>
    public async Task<IReadOnlySet<Guid>> ListManagedAsync(Guid userId, CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CampCaller>().IsCampsAdminAsync(userId, ct)
            ? (await GetCachedCampsAsync(ct)).Select(camp => camp.Id).ToHashSet()
            : await scope.ServiceProvider.GetRequiredService<CampLeads>().ListManagedAsync(userId, ct);
    }

    public async Task<IReadOnlyList<RoleOwnerInfo>> ListAsync(CancellationToken ct = default) =>
        [.. (await GetCachedCampsAsync(ct)).Select(camp => new RoleOwnerInfo(
            camp.Id, camp.Slug, camp.Active?.Name ?? camp.Slug, IsHidden: !camp.Seasons.Any(s => s.IsPublic), $"/Barrios/{camp.Slug}"))];

    /// <summary>
    /// Camp leads hold <c>Camp.Manage</c> through the camp's role in Roles. This covers those still held on a season, and
    /// goes when the <c>camps.move-leads</c> handover is retired.
    /// </summary>
    public async Task<IReadOnlyList<Holding>> GetHoldingsAsync(CancellationToken ct = default) =>
        [.. (await WithLeadsAsync(leads => leads.ListOnSeasonsAsync(ct)))
            .Select(l => new Holding(l.UserId, CampOwner.Of(l.CampId), IsCoordinator: false, [CampsPermissions.Manage], "Camp lead"))
            .Distinct()];

    public async Task<IReadOnlyDictionary<Guid, EntityName>> ResolveNamesAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        await EnsureWarmedAsync(ct);
        var camps = Values.Where(camp => ids.Contains(camp.Id) && camp.Seasons.Count > 0)
            .Select(camp => (camp.Id, Name: new EntityName(camp.Active!.Name, camp.Slug)));
        var seasons = Values.SelectMany(camp => camp.Seasons.Where(season => ids.Contains(season.Id))
            .Select(season => (season.Id, Name: new EntityName(season.Name, camp.Slug))));
        return camps.Concat(seasons).ToDictionary(row => row.Id, row => row.Name);
    }

    public async Task<IReadOnlyList<CampInfo>> GetAllCampsAsync(CancellationToken cancellationToken = default) =>
        await FillHoldersAsync(await GetCachedCampsAsync(cancellationToken), cancellationToken);

    /// <summary>Without role holders: Roles calls this section back through these, so they must not ask Roles.</summary>
    internal async Task<IReadOnlyList<CampInfo>> GetCachedCampsAsync(CancellationToken ct)
    {
        await EnsureWarmedAsync(ct);
        return [.. Values];
    }

    private async Task<IReadOnlyList<CampInfo>> FillHoldersAsync(IReadOnlyList<CampInfo> camps, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<CampSeasonRoles>().FillAsync(camps, ct);
    }

    public async Task<CampInfo?> GetCampBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        await EnsureWarmedAsync(cancellationToken);
        var normalizedSlug = slug.ToLowerInvariant();
        var cached = Values.FirstOrDefault(camp =>
            string.Equals(camp.Slug, normalizedSlug, StringComparison.Ordinal));
        return cached is null
            ? await WithInnerAsync(inner => inner.GetCampBySlugAsync(slug, cancellationToken))
            : (await FillHoldersAsync([cached], cancellationToken))[0];
    }

    public async Task<CampInfo?> GetCampByIdAsync(Guid campId, CancellationToken cancellationToken = default)
    {
        await EnsureWarmedAsync(cancellationToken);
        return TryGet(campId, out var cached)
            ? (await FillHoldersAsync([cached], cancellationToken))[0]
            : await WithInnerAsync(inner => inner.GetCampByIdAsync(campId, cancellationToken));
    }

    public async Task<CampInfo?> GetCampWithoutRolesAsync(Guid campId, CancellationToken cancellationToken = default)
    {
        await EnsureWarmedAsync(cancellationToken);
        return TryGet(campId, out var cached)
            ? cached
            : await WithInnerAsync(inner => inner.GetCampWithoutRolesAsync(campId, cancellationToken));
    }

    public async Task<IReadOnlyList<CampInfo>> GetCampsForEventAsync(
        Guid eventSettingsId, CancellationToken cancellationToken = default) =>
        await FillHoldersAsync(await GetCachedCampsForEventAsync(eventSettingsId, cancellationToken), cancellationToken);

    private async Task<IReadOnlyList<CampInfo>> GetCachedCampsForEventAsync(Guid eventSettingsId, CancellationToken cancellationToken)
    {
        if ((await GetSettingsAsync(cancellationToken)).Events.All(e => e.EventSettingsId != eventSettingsId))
            return [];
        await EnsureWarmedAsync(cancellationToken);
        return [.. Values
            .Where(camp => camp.Seasons.Any(s => s.EventSettingsId == eventSettingsId))
            .Select(camp => camp with { Seasons = [.. camp.Seasons.Where(s => s.EventSettingsId == eventSettingsId)] })];
    }

    public async Task<CampSettingsInfo> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var snapshot = _settings ?? await LoadSettingsAsync(cancellationToken);
        // The active event is Settings-owned and making another event active is not a change this section hears
        // about, so it is resolved live on every read; only the rest of the snapshot is cached.
        return snapshot with { ActiveEventSettingsId = GetActiveEventId() };
    }

    public Task<IReadOnlyList<EarlyEntryGrant>> GetEarlyEntriesAsync(CancellationToken ct) =>
        WithInnerAsync(inner => inner.GetEarlyEntriesAsync(ct));

    public Guid? GetActiveEventId()
    {
        using var scope = scopeFactory.CreateScope();
        return scope.ServiceProvider.GetRequiredKeyedService<ICampManagement>(InnerServiceKey).GetActiveEventId();
    }

    // Sharing is viewer-specific. Never put filtered declarations in the shared camp snapshot.
    public Task<IReadOnlyDictionary<Guid, CampingInfo>> GetVisibleCampingAsync(
        Guid? eventSettingsId = null, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetVisibleCampingAsync(eventSettingsId, ct));

    public Task<MyCampingPlan?> GetMyPlanAsync(CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetMyPlanAsync(ct));

    public Task<string?> DeclareCampingAsync(Guid eventSettingsId, CampingChoice choice,
        CampingVisibility visibility, Guid? campId, CancellationToken ct = default) =>
        MutateAsync(async () =>
        {
            var error = await WithInnerAsync(inner =>
                inner.DeclareCampingAsync(eventSettingsId, choice, visibility, campId, ct));
            // Switching camps can withdraw a pending request in a different camp.
            if (error is null) RefreshAll();
            return error;
        });

    public Task<IReadOnlyList<FreeCampingResources>> GetFreeCampingAsync(CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.GetFreeCampingAsync(ct));

    public Task<bool> SaveFreeCampingAsync(Guid eventSettingsId, string? freeWaterUrl, string? freeCampingMapUrl,
        string? freeCampingGuide, CancellationToken ct = default) =>
        WithInnerAsync(inner => inner.SaveFreeCampingAsync(
            eventSettingsId, freeWaterUrl, freeCampingMapUrl, freeCampingGuide, ct));

    public Task<CampEditData?> GetCampEditDataAsync(
        Guid campId, Guid? eventSettingsId = null, CancellationToken cancellationToken = default) =>
        WithInnerAsync(inner => inner.GetCampEditDataAsync(campId, eventSettingsId, cancellationToken));

    public Task<IReadOnlyList<CampSearchHit>> SearchHiddenAsync(
        string query, CancellationToken cancellationToken = default) =>
        WithInnerAsync(inner => inner.SearchHiddenAsync(query, cancellationToken));

    public async Task<IReadOnlyList<CampSearchHit>> SearchAsync(
        string query, int max, CancellationToken cancellationToken = default)
    {
        // Public camps come from the cached CampInfo snapshot; only a camps admin's hidden ones reach the DB.
        if (string.IsNullOrWhiteSpace(query) || max <= 0)
            return [];

        var activeEventId = (await GetSettingsAsync(cancellationToken)).ActiveEventSettingsId;

        // A pasted GUID jumps straight to that camp (any status).
        if (Guid.TryParse(query, out var id))
        {
            await EnsureWarmedAsync(cancellationToken);
            var camp = Values.FirstOrDefault(c => c.Id == id);
            if (camp is null)
                return [];
            var byIdSeason = activeEventId is { } eventId ? camp.GetSeasonForEvent(eventId) : null;
            return
            [
                new CampSearchHit(
                    camp.Id, byIdSeason?.Name ?? camp.Slug, StringSearchExtensions.ExactNameScore),
            ];
        }

        // Case-insensitive name match against the active-event season name.
        if (activeEventId is null)
            return [];
        var camps = await GetCachedCampsForEventAsync(activeEventId.Value, cancellationToken);
        var trimmed = query.Trim();
        var hits = new List<CampSearchHit>();
        foreach (var camp in camps)
        {
            var season = camp.Seasons.FirstOrDefault(s =>
                s.IsPublic
                && s.Name.Contains(trimmed, StringComparison.OrdinalIgnoreCase));
            if (season is not null)
                hits.Add(new CampSearchHit(camp.Id, season.Name, season.Name.NameMatchScore(trimmed)));
        }
        hits.AddRange(await SearchHiddenAsync(trimmed, cancellationToken));

        return [.. hits
            .OrderByDescending(hit => hit.Score)
            .ThenBy(hit => hit.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(hit => hit.CampId)
            .Take(max)];
    }

    public async Task<CampSeasonInfo?> GetCampSeasonByIdAsync(
        Guid campSeasonId, CancellationToken cancellationToken = default)
    {
        await EnsureWarmedAsync(cancellationToken);
        if (Values.FirstOrDefault(camp => camp.Seasons.Any(s => s.Id == campSeasonId)) is { } cached)
            return (await FillHoldersAsync([cached], cancellationToken))[0].Seasons.First(s => s.Id == campSeasonId);

        return await WithInnerAsync(inner => inner.GetCampSeasonByIdAsync(campSeasonId, cancellationToken));
    }

    public async Task<IReadOnlyList<(Guid CampId, string CampName, string CampSlug, Guid CampSeasonId,
            CampSeasonStatus Status, int TargetMemberCount, int? JoinedMemberCount)>>
        GetCampSeasonsForComplianceAsync(Guid eventSettingsId, CancellationToken ct = default)
    {
        var camps = await GetCachedCampsForEventAsync(eventSettingsId, ct);
        return [.. camps
            .SelectMany(camp => camp.Seasons
                .Select(season => (
                    CampId: camp.Id,
                    CampName: season.Name,
                    CampSlug: camp.Slug,
                    CampSeasonId: season.Id,
                    season.Status,
                    TargetMemberCount: season.MemberCount,
                    season.JoinedMemberCount)))];
    }

    public Task<CampWriteResult<Camp>> CreateCampAsync(
        string name, string contactEmail, string contactPhone,
        string? webOrSocialUrl, List<CampLink>? links, bool isSwissCamp, int timesAtNowhere,
        CampSeasonData seasonData, List<string>? historicalNames, Guid eventSettingsId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var camp = await WithInnerAsync(inner => inner.CreateCampAsync(
                name, contactEmail, contactPhone, webOrSocialUrl,
                links, isSwissCamp, timesAtNowhere, seasonData, historicalNames, eventSettingsId,
                cancellationToken));
            if (camp.Value is { } created)
            {
                // Roles finds the camp through this cache, so it has to be dropped before the first lead goes in.
                InvalidateCamp(created.Id);
                await AddLeadAsync(created.CreatedByUserId, leads => leads.AddFirstAsync(created.Id, created.CreatedByUserId, cancellationToken), cancellationToken);
                var sizes = await GetSizesAsync(cancellationToken);
                await SyncRolesAsync(sizes.Where(s => created.Seasons.Any(season => season.Id == s.Key)), cancellationToken);
            }

            return camp;
        });

    public Task<CampWriteResult<CampSeason>> OptInToSeasonAsync(
        Guid campId, Guid eventSettingsId, CancellationToken cancellationToken = default) =>
        ResizeAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.OptInToSeasonAsync(campId, eventSettingsId, cancellationToken));
            InvalidateCamp(campId);
            return result;
        }, cancellationToken);

    public Task<CampUpdateResult> UpdateSeasonAsync(
        Guid scopedCampId, Guid seasonId, CampSeasonData data, CancellationToken cancellationToken = default) =>
        ResizeAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.UpdateSeasonAsync(scopedCampId, seasonId, data, cancellationToken));
            await InvalidateBySeasonAsync(seasonId, cancellationToken);
            return result;
        }, cancellationToken);

    public Task<CampAdminMutationResult> ApproveSeasonAsync(
        Guid seasonId, string? notes, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.ApproveSeasonAsync(seasonId, notes, cancellationToken));
            if (result.Succeeded) await InvalidateBySeasonAsync(seasonId, cancellationToken);
            return result;
        });

    public Task<CampAdminMutationResult> RejectSeasonAsync(
        Guid seasonId, string notes, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.RejectSeasonAsync(seasonId, notes, cancellationToken));
            if (result.Succeeded) await InvalidateBySeasonAsync(seasonId, cancellationToken);
            return result;
        });

    public Task<CampUpdateResult> WithdrawSeasonAsync(
        Guid scopedCampId, Guid seasonId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.WithdrawSeasonAsync(scopedCampId, seasonId, cancellationToken));
            await InvalidateBySeasonAsync(seasonId, cancellationToken);
            return result;
        });

    public Task<CampAdminMutationResult> ReactivateSeasonAsync(Guid seasonId, CancellationToken cancellationToken = default) =>
        ResizeAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.ReactivateSeasonAsync(seasonId, cancellationToken));
            if (result.Succeeded) await InvalidateBySeasonAsync(seasonId, cancellationToken);
            return result;
        }, cancellationToken);

    public Task<CampUpdateResult> MarkSeasonFullAsync(
        Guid scopedCampId, Guid seasonId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.MarkSeasonFullAsync(scopedCampId, seasonId, cancellationToken));
            await InvalidateBySeasonAsync(seasonId, cancellationToken);
            return result;
        });

    public Task<CampUpdateResult> UpdateCampAsync(
        CampUpdateInput input, CancellationToken cancellationToken = default) =>
        ResizeAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.UpdateCampAsync(input, cancellationToken));
            // The inner can report failure after committing camp fields.
            InvalidateCamp(input.CampId);
            return result;
        }, cancellationToken);

    public Task<CampAdminMutationResult> DeleteCampAsync(Guid campId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.DeleteCampAsync(campId, cancellationToken));
            // Tombstone without flipping warmth — preserves the all-rows invariant.
            DeleteKey(campId);
            return result;
        });

    public Task<CampUpdateResult> AddHistoricalNameAsync(
        Guid campId, string name, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.AddHistoricalNameAsync(campId, name, cancellationToken));
            InvalidateCamp(campId);
            return result;
        });

    public Task<CampUpdateResult> RemoveHistoricalNameAsync(
        Guid scopedCampId, Guid historicalNameId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.RemoveHistoricalNameAsync(scopedCampId, historicalNameId, cancellationToken));
            InvalidateCamp(scopedCampId);
            return result;
        });

    public Task<CampUpdateResult> UploadImageAsync(
        Guid campId, Stream fileStream, string fileName, string contentType, long length,
        CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.UploadImageAsync(
                campId, fileStream, fileName, contentType, length, cancellationToken));
            if (result.Succeeded)
                InvalidateCamp(campId);
            return result;
        });

    public Task<CampUpdateResult> DeleteImageAsync(
        Guid scopedCampId, Guid imageId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.DeleteImageAsync(scopedCampId, imageId, cancellationToken));
            InvalidateCamp(scopedCampId);
            return result;
        });

    public Task ReorderImagesAsync(
        Guid campId, List<Guid> imageIdsInOrder, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => inner.ReorderImagesAsync(campId, imageIdsInOrder, cancellationToken));
            InvalidateCamp(campId);
        });

    public Task<IReadOnlyList<CampEventRegistration>> GetRegistrationByEventAsync(CancellationToken cancellationToken = default) =>
        WithInnerAsync(inner => inner.GetRegistrationByEventAsync(cancellationToken));

    public Task OpenSeasonAsync(Guid eventSettingsId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => inner.OpenSeasonAsync(eventSettingsId, cancellationToken));
            await InvalidateSettingsAsync(cancellationToken);
        });

    public Task SetRegistrationInfoAsync(
        Guid eventSettingsId, string? registrationInfo, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => inner.SetRegistrationInfoAsync(eventSettingsId, registrationInfo, cancellationToken));
            await InvalidateSettingsAsync(cancellationToken);
        });

    public Task CloseSeasonAsync(Guid eventSettingsId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => inner.CloseSeasonAsync(eventSettingsId, cancellationToken));
            await InvalidateSettingsAsync(cancellationToken);
        });

    /// <summary>
    /// The registration catalogue, the active event and each season's event name and date come from Settings, so an event save can change them. Bumps the version so a load already in flight returns its result without publishing it.
    /// </summary>
    public void EventSettingsChanged(Guid eventSettingsId)
    {
        Interlocked.Increment(ref _settingsVersion);
        _settings = null;
        RefreshAll();
    }

    public Task SetNameLockDateAsync(
        Guid eventSettingsId, LocalDate lockDate, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => inner.SetNameLockDateAsync(eventSettingsId, lockDate, cancellationToken));
            // Touches every season of the event — RefreshAll.
            RefreshAll();
            await InvalidateSettingsAsync(cancellationToken);
        });

    // Membership writes — invalidate the parent camp (EeGrantedCount + MemberCount move).

    public Task<CampMemberRequestResult> RequestCampMembershipAsync(
        Guid campId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.RequestCampMembershipAsync(campId, cancellationToken));
            InvalidateCamp(campId);
            return result;
        });

    public Task<CampMembershipMutationResult> ApproveCampMemberAsync(
        Guid scopedCampId, Guid campMemberId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.ApproveCampMemberAsync(scopedCampId, campMemberId, cancellationToken));
            InvalidateCamp(scopedCampId);
            return result;
        });

    public Task<CampMembershipMutationResult> RejectCampMemberAsync(
        Guid scopedCampId, Guid campMemberId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.RejectCampMemberAsync(scopedCampId, campMemberId, cancellationToken));
            InvalidateCamp(scopedCampId);
            return result;
        });

    public Task<CampMembershipMutationResult> RemoveCampMemberAsync(
        Guid scopedCampId, Guid campMemberId,
        CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.RemoveCampMemberAsync(scopedCampId, campMemberId, cancellationToken));
            InvalidateCamp(scopedCampId);
            return result;
        });

    public Task<Guid?> EnsureActiveCampMemberAsync(
        Guid campSeasonId, Guid userId, Guid actorUserId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var memberId = await WithInnerAsync(inner => inner.EnsureActiveCampMemberAsync(
                campSeasonId, userId, actorUserId, cancellationToken));
            RefreshAll();
            return memberId;
        });

    public Task<AddCampMemberOutcome> AddCampMemberToActiveSeasonAsync(
        Guid campId, Guid userId,
        CancellationToken cancellationToken = default, Guid? eventSettingsId = null) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.AddCampMemberToActiveSeasonAsync(
                campId, userId, cancellationToken, eventSettingsId));
            InvalidateCamp(campId);
            return result;
        });

    public Task<CampMembershipMutationResult> WithdrawCampMembershipRequestAsync(
        Guid campMemberId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            // No campId on the API surface — RefreshAll.
            var result = await WithInnerAsync(inner => inner.WithdrawCampMembershipRequestAsync(campMemberId, cancellationToken));
            RefreshAll();
            return result;
        });

    public Task<CampMembershipMutationResult> LeaveCampAsync(
        Guid campMemberId, CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            // No campId on the API surface; can move EeGrantedCount — RefreshAll on success.
            var result = await WithInnerAsync(inner => inner.LeaveCampAsync(campMemberId, cancellationToken));
            if (result.Succeeded)
                RefreshAll();
            return result;
        });

    public Task<CampAdminMutationResult> SetCampSeasonEeSlotCountAsync(
        Guid campSeasonId, int slotCount,
        CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.SetCampSeasonEeSlotCountAsync(campSeasonId, slotCount, cancellationToken));
            if (result.Succeeded)
                await InvalidateBySeasonAsync(campSeasonId, cancellationToken);
            return result;
        });

    public Task<SetEarlyEntryOutcome> SetEarlyEntryAsync(
        Guid scopedCampId, Guid campMemberId, bool granted,
        CancellationToken cancellationToken = default) =>
        MutateAsync(async () =>
        {
            var result = await WithInnerAsync(inner => inner.SetEarlyEntryAsync(
                scopedCampId, campMemberId, granted, cancellationToken));
            InvalidateCamp(scopedCampId);
            return result;
        });

    public Task ReassignAsync(
        Guid mergedFromUserId, Guid mergedToUserId, Guid actorUserId, Instant now,
        CancellationToken ct) =>
        MutateAsync(async () =>
        {
            await WithInnerMergeAsync(inner => inner.ReassignAsync(mergedFromUserId, mergedToUserId, actorUserId, now, ct));
            // Lead reassignment can touch any camp — RefreshAll.
            RefreshAll();
        });

    // ICampRoleService — a change to the catalogue reaches the camps' roles in Roles. Everything else passes through.

    Task<IReadOnlyList<CampRoleDefinitionInfo>> ICampRoleService.ListDefinitionsAsync(
        bool includeDeactivated, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.ListDefinitionsAsync(includeDeactivated, ct));

    Task<CampRoleDefinitionInfo?> ICampRoleService.GetDefinitionByIdAsync(Guid id, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.GetDefinitionByIdAsync(id, ct));

    Task<CampRoleDefinitionInfo?> ICampRoleService.GetDefinitionBySlugAsync(string slug, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.GetDefinitionBySlugAsync(slug, ct));

    string ICampRoleService.BuildGroupKey(int year, string slug)
    {
        using var scope = scopeFactory.CreateScope();
        return scope.ServiceProvider.GetRequiredKeyedService<ICampRoleService>(InnerServiceKey)
            .BuildGroupKey(year, slug);
    }

    Task<CampRoleDrillDownData?> ICampRoleService.BuildDrillDownAsync(
        Guid roleDefinitionId, Guid eventSettingsId, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.BuildDrillDownAsync(roleDefinitionId, eventSettingsId, ct));

    Task<CampAdminMutationResult> ICampRoleService.CreateDefinitionAsync(
        CampRoleDefinitionInput input, CancellationToken ct) =>
        ChangeCatalogueAsync(inner => inner.CreateDefinitionAsync(input, ct), result => result.Succeeded, ct);

    async Task<UpdateCampRoleDefinitionResult> ICampRoleService.UpdateDefinitionAsync(
        Guid id, CampRoleDefinitionInput input, CancellationToken ct)
    {
        var former = await WithInnerRolesAsync(inner => inner.GetDefinitionByIdAsync(id, ct));
        return await ChangeCatalogueAsync(
            inner => inner.UpdateDefinitionAsync(id, input, ct),
            result => result.Status == UpdateCampRoleDefinitionStatus.Updated, ct,
            former is null ? null : (former.Name, input.Name));
    }

    Task<bool> ICampRoleService.DeactivateDefinitionAsync(Guid id, CancellationToken ct) =>
        ChangeCatalogueAsync(inner => inner.DeactivateDefinitionAsync(id, ct), changed => changed, ct);

    Task<bool> ICampRoleService.ReactivateDefinitionAsync(Guid id, CancellationToken ct) =>
        ChangeCatalogueAsync(inner => inner.ReactivateDefinitionAsync(id, ct), changed => changed, ct);

    /// <summary>The seasons of the active event and those open for registration get the changed catalogue.</summary>
    private async Task<T> ChangeCatalogueAsync<T>(
        Func<ICampRoleService, Task<T>> write, Func<T, bool> changed, CancellationToken ct, (string From, string To)? renamed = null)
    {
        var result = await WithInnerRolesAsync(write);
        if (!changed(result)) return result;
        var settings = await GetSettingsAsync(ct);
        var current = settings.Events.Where(e => e.RegistrationOpen || e.EventSettingsId == settings.ActiveEventSettingsId)
            .Select(e => e.EventSettingsId).ToHashSet();
        var seasons = (await GetCachedCampsAsync(ct)).SelectMany(camp => camp.Seasons)
            .Where(season => current.Contains(season.EventSettingsId)).Select(season => season.Id).ToHashSet();
        await SyncRolesAsync((await GetSizesAsync(ct)).Where(s => seasons.Contains(s.Key)), ct, renamed);
        return result;
    }

    Task<CampRolesPanelData> ICampRoleService.BuildPanelAsync(Guid campSeasonId, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.BuildPanelAsync(campSeasonId, ct));

    Task<CampRoleAssignmentInfo?> ICampRoleService.GetAssignmentByIdAsync(Guid assignmentId, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.GetAssignmentByIdAsync(assignmentId, ct));

    Task<bool> ICampRoleService.UnassignAsync(Guid assignmentId, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.UnassignAsync(assignmentId, ct));

    Task<IReadOnlyDictionary<Guid, IReadOnlyList<CampDirectoryRoleSummary>>>
        ICampRoleService.GetDirectoryRoleSummariesAsync(Guid eventSettingsId, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.GetDirectoryRoleSummariesAsync(eventSettingsId, ct));

    Task<CampComplianceMatrixData?> ICampRoleService.BuildComplianceMatrixAsync(Guid eventSettingsId, CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.BuildComplianceMatrixAsync(eventSettingsId, ct));

    Task<int> ICampRoleService.SeedSystemRolesAsync(CancellationToken ct) =>
        ChangeCatalogueAsync(inner => inner.SeedSystemRolesAsync(ct), created => created > 0, ct);

    Task<IReadOnlyList<CampSpecialRole>> ICampRoleService.GetMissingSpecialRolesAsync(CancellationToken ct) =>
        WithInnerRolesAsync(inner => inner.GetMissingSpecialRolesAsync(ct));

    // IUserDataContributor — erasure empties the rosters the projection carries. The user's
    // camps span an unbounded set and the delete does not hand back their ids: RefreshAll.

    public IReadOnlyDictionary<string, string?> ErasureDeclaration => CampService.Erasure;

    public Task<IReadOnlyList<UserDataSlice>> ContributeForUserAsync(Guid userId, CancellationToken ct) =>
        WithInnerAsync(inner => inner.ContributeForUserAsync(userId, ct));

    public Task EraseForUserAsync(Guid userId, CancellationToken ct) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => inner.EraseForUserAsync(userId, ct));
            RefreshAll();
        });

    // Per-camp precision is aspirational: every invalidation drops the whole projection. campId feeds the debug log
    // and keeps call sites naming the changed camp.
    private void InvalidateCamp(Guid campId)
    {
        logger.LogDebug("CampInfo invalidate campId={CampId}", campId);
        RefreshAll();
    }

    private async Task InvalidateSettingsAsync(CancellationToken ct)
    {
        await _settingsLock.WaitAsync(ct);
        try
        {
            _settings = null;
        }
        finally
        {
            _settingsLock.Release();
        }
    }

    /// <summary>Caches every camp with its full history: the dataset is small.</summary>
    protected override async Task WarmAllAsync(Action<Guid, CampInfo> publish, CancellationToken ct)
    {
        foreach (var camp in await WithInnerAsync(inner => inner.GetAllCampsAsync(ct)))
            publish(camp.Id, camp);
    }

    /// <summary>Drop the dict; next read triggers a fresh <see cref="WarmAllAsync"/>.</summary>
    private void RefreshAll() => Clear();

    private async Task<CampSettingsInfo> LoadSettingsAsync(CancellationToken ct)
    {
        await _settingsLock.WaitAsync(ct);
        try
        {
            if (_settings is not null) return _settings;
            var version = Volatile.Read(ref _settingsVersion);
            var loaded = await WithInnerAsync(inner => inner.GetSettingsAsync(ct));
            if (version == Volatile.Read(ref _settingsVersion))
                _settings = loaded;
            return loaded;
        }
        finally
        {
            _settingsLock.Release();
        }
    }

    private async Task InvalidateBySeasonAsync(Guid seasonId, CancellationToken ct)
    {
        foreach (var camp in Values)
        {
            if (camp.Seasons.Any(s => s.Id == seasonId))
            {
                InvalidateCamp(camp.Id);
                return;
            }
        }
        var season = await WithInnerAsync(inner => inner.GetCampSeasonByIdAsync(seasonId, ct));
        if (season is not null)
            InvalidateCamp(season.CampId);
    }

    // Writes and their invalidation can fail after committing. Clear both cache shapes
    // before propagating the original failure; cleanup must survive request cancellation.
    private async Task<T> MutateAsync<T>(Func<Task<T>> mutation)
    {
        try
        {
            return await mutation();
        }
        catch
        {
            RefreshAll();
            await InvalidateSettingsAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>For a write that can add a season or change its size: afterwards its roles have the places that size needs.</summary>
    private Task<T> ResizeAsync<T>(Func<Task<T>> mutation, CancellationToken ct) =>
        MutateAsync(async () =>
        {
            var before = await GetSizesAsync(ct);
            var result = await mutation();
            var changed = (await GetSizesAsync(ct))
                .Where(size => !before.TryGetValue(size.Key, out var count) || count != size.Value);
            await SyncRolesAsync(changed, ct);
            return result;
        });

    /// <summary>Expected humans of every season that has roles.</summary>
    private async Task<IReadOnlyDictionary<Guid, int>> GetSizesAsync(CancellationToken ct) =>
        (await GetCachedCampsAsync(ct)).SelectMany(camp => camp.Seasons).Where(CampSeasonRoleOwner.HasRoles)
            .ToDictionary(season => season.Id, season => season.MemberCount);

    private async Task SyncRolesAsync(
        IEnumerable<KeyValuePair<Guid, int>> sizes, CancellationToken ct, (string From, string To)? renamed = null)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var seasonRoles = scope.ServiceProvider.GetRequiredService<CampSeasonRoles>();
        if (renamed is var (from, to) && !string.Equals(from, to, StringComparison.Ordinal))
            await seasonRoles.RenameAsync(from, to, ct);
        await seasonRoles.SyncAsync(sizes.ToDictionary(), ct);
    }

    private Task MutateAsync(Func<Task> mutation) =>
        MutateAsync(async () =>
        {
            await mutation();
            return true;
        });

    private async Task<T> WithLeadsAsync<T>(Func<CampLeads, Task<T>> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<CampLeads>());
    }

    private async Task AddLeadAsync(Guid userId, Func<CampLeads, Task> add, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        await add(scope.ServiceProvider.GetRequiredService<CampLeads>());
        await scope.ServiceProvider.GetRequiredService<ISystemTeamSync>()
            .SyncMembershipForUserAsync(userId, SystemTeamType.BarrioLeads, ct);
    }

    private async Task<T> WithInnerAsync<T>(Func<ICampManagement, Task<T>> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var inner = scope.ServiceProvider.GetRequiredKeyedService<ICampManagement>(InnerServiceKey);
        return await work(inner);
    }

    private async Task WithInnerAsync(Func<ICampManagement, Task> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var inner = scope.ServiceProvider.GetRequiredKeyedService<ICampManagement>(InnerServiceKey);
        await work(inner);
    }

    private async Task WithInnerMergeAsync(Func<IUserMerge, Task> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var inner = scope.ServiceProvider.GetRequiredKeyedService<IUserMerge>(InnerServiceKey);
        await work(inner);
    }

    private async Task<T> WithInnerRolesAsync<T>(Func<ICampRoleService, Task<T>> work)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var inner = scope.ServiceProvider.GetRequiredKeyedService<ICampRoleService>(InnerServiceKey);
        return await work(inner);
    }

    // Leaf carves: pass-throughs, since a decorator may not reach the repository itself.

    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> GetActiveLeadUserIdsAsync(CancellationToken cancellationToken = default) =>
        WithInnerLeadDirectoryAsync(inner => inner.GetActiveLeadUserIdsAsync(cancellationToken));

    /// <inheritdoc />
    public Task<bool> IsLeadAnywhereAsync(Guid userId, CancellationToken cancellationToken = default) =>
        WithInnerLeadDirectoryAsync(inner => inner.IsLeadAnywhereAsync(userId, cancellationToken));

    /// <summary>The dev seeders act for named people, so these go to the inner service's actor-taking writes.</summary>
    Task<Guid> ICampSeeding.CreateCampForSeedAsync(
        Guid createdByUserId, string name, string contactEmail, string contactPhone,
        bool isSwissCamp, int timesAtNowhere, CampSeasonData seasonData, Guid eventSettingsId,
        CancellationToken cancellationToken) =>
        MutateAsync(async () =>
        {
            var campId = await WithInnerAsync(inner => ((ICampSeeding)inner).CreateCampForSeedAsync(
                createdByUserId, name, contactEmail, contactPhone, isSwissCamp, timesAtNowhere, seasonData,
                eventSettingsId, cancellationToken));
            InvalidateCamp(campId);
            await AddLeadAsync(createdByUserId, leads => leads.SeedAsync(campId, createdByUserId, cancellationToken), cancellationToken);
            return campId;
        });

    /// <inheritdoc />
    Task ICampSeeding.OptInToSeasonAsync(Guid campId, Guid eventSettingsId, CancellationToken cancellationToken) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => ((ICampSeeding)inner).OptInToSeasonAsync(campId, eventSettingsId, cancellationToken));
            InvalidateCamp(campId);
        });

    /// <inheritdoc />
    Task ICampSeeding.ApproveSeasonAsync(Guid seasonId, Guid reviewedByUserId, string? notes, CancellationToken cancellationToken) =>
        MutateAsync(async () =>
        {
            await WithInnerAsync(inner => ((ICampSeeding)inner).ApproveSeasonAsync(seasonId, reviewedByUserId, notes, cancellationToken));
            await InvalidateBySeasonAsync(seasonId, cancellationToken);
        });

    /// <inheritdoc />
    async Task ICampSeeding.AddLeadAsync(Guid campId, Guid userId, CancellationToken cancellationToken)
    {
        if (await EnsureMemberAsync(campId, userId, userId, cancellationToken) is { } refusal)
            throw new InvalidOperationException(refusal);
        await AddLeadAsync(userId, leads => leads.SeedAsync(campId, userId, cancellationToken), cancellationToken);
    }

    private async Task<T> WithInnerLeadDirectoryAsync<T>(Func<ICampLeadDirectory, Task<T>> work)
    {
        using var scope = scopeFactory.CreateScope();
        var inner = scope.ServiceProvider.GetRequiredKeyedService<ICampManagement>(InnerServiceKey);
        return await work((ICampLeadDirectory)inner);
    }


}
