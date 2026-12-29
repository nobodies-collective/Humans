using Humans.Camps.Authorization;
using Humans.Permissions.Contracts;
using Humans.Roles.Contracts;
using Microsoft.Extensions.Localization;

namespace Humans.Camps.Services;

/// <summary>Camp seasons as owners of roles, run by whoever runs the camp's own roles.</summary>
internal sealed class CampSeasonRoleOwner(CachingCampService camps, IStringLocalizer<CampsResource> localizer)
    : IOwnerKind, IRoleOwner
{
    public string Kind => CampSeasonOwner.Kind;

    public long Version => camps.Version;

    public async Task<IReadOnlyList<OwnerNode>> GetOwnersAsync(CancellationToken ct = default) =>
        [.. (await camps.GetCachedCampsAsync(ct)).SelectMany(camp => camp.Seasons)
            .Select(season => new OwnerNode(season.Id, ParentId: null, IsActive: HasRoles(season), IsSystem: false))];

    public async Task<string?> EnsureMemberAsync(Guid ownerId, Guid userId, Guid actorUserId, CancellationToken ct = default)
    {
        var season = (await camps.GetCachedCampsAsync(ct)).SelectMany(camp => camp.Seasons).FirstOrDefault(s => s.Id == ownerId);
        if (season is null)
            return localizer["Camps_Flash_NoActiveSeason"].Value;
        if (season.ActiveMembers.Any(m => m.UserId == userId))
            return null;

        return await camps.EnsureActiveCampMemberAsync(ownerId, userId, actorUserId, ct) is null
            ? localizer["Camps_Flash_RoleMemberNotFound"].Value
            : null;
    }

    public async Task<IReadOnlySet<Guid>> ListManagedAsync(Guid userId, CancellationToken ct = default)
    {
        var managed = await camps.ListManagedAsync(userId, ct);
        return (await camps.GetCachedCampsAsync(ct)).Where(camp => managed.Contains(camp.Id))
            .SelectMany(camp => camp.Seasons).Select(season => season.Id).ToHashSet();
    }

    public async Task<IReadOnlyList<RoleOwnerInfo>> ListAsync(CancellationToken ct = default) =>
        [.. (await camps.GetCachedCampsAsync(ct)).SelectMany(camp => camp.Seasons.Select(season => new RoleOwnerInfo(
            season.Id, $"{camp.Slug}-{SlugHelper.GenerateSlug(season.EventName)}", $"{season.Name} {season.EventName}",
            IsHidden: !season.IsPublic, $"/Barrios/{camp.Slug}/Season/{season.EventSettingsId}")))];

    /// <summary>A rejected or withdrawn season gets no new roles.</summary>
    internal static bool HasRoles(CampSeasonInfo season) =>
        season.Status is CampSeasonStatus.Pending or CampSeasonStatus.Active or CampSeasonStatus.Full;
}
