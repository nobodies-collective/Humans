using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Camps.Authorization;
using Humans.Permissions.Contracts;
using Humans.Users.Contracts;

namespace Humans.Camps.Services;

/// <summary>Who the caller is to Camps: Camps Admin (or Admin), a camp's lead, or anyone signed in.</summary>
internal sealed class CampCaller(
    ICurrentUserContext caller, ISystemRoleService systemRoles, IUserService users, ICampService camps,
    IPermissionService permissions)
{
    public Guid RequireUserId() => caller.RequireUserId();

    public async Task<Guid?> GetViewerAsync(CancellationToken ct) =>
        caller.UserId is { } id ? (await users.GetUserInfoAsync(id, ct))?.Id ?? id : null;

    public Task<bool> CanManageFreeCampingAsync(CancellationToken ct) =>
        permissions.HasAsync(Section.FreeCampingManage, ct);

    public async Task<Guid> RequireFreeCampingAdminAsync(CancellationToken ct)
    {
        var id = caller.RequireUserId();
        if (!await CanManageFreeCampingAsync(ct))
            throw new AccessDeniedException("Free Camping management permission required.");
        return id;
    }

    /// <summary>The caller, when they hold Camps Admin or Admin.</summary>
    public async Task<Guid> RequireCampsAdminAsync(CancellationToken cancellationToken)
    {
        var userId = caller.RequireUserId();
        if (!await IsCampsAdminAsync(userId, cancellationToken))
            throw new AccessDeniedException("Only Camps Admin or Admin does this.");
        return userId;
    }

    /// <summary>The caller, when they hold Admin.</summary>
    public async Task<Guid> RequireAdminAsync(CancellationToken cancellationToken)
    {
        var userId = caller.RequireUserId();
        if (!await systemRoles.IsUserAdminAsync(userId, cancellationToken))
            throw new AccessDeniedException("Only Admin does this.");
        return userId;
    }

    /// <summary>The caller, when they hold <c>Camp.Manage</c> on the camp.</summary>
    public async Task<Guid> RequireCampManagerAsync(Guid campId, CancellationToken cancellationToken)
    {
        var userId = caller.RequireUserId();
        if (!await permissions.HasAsync(CampsPermissions.Manage, CampOwner.Of(campId), cancellationToken))
            throw new AccessDeniedException("Only the camp's leads do this.");
        return userId;
    }

    /// <summary>As <see cref="RequireCampManagerAsync"/>, for the camp that owns the season.</summary>
    public async Task<Guid> RequireSeasonManagerAsync(Guid campSeasonId, CancellationToken cancellationToken)
    {
        var season = await camps.GetCampSeasonByIdAsync(campSeasonId, cancellationToken)
            ?? throw new AccessDeniedException("Only the camp's leads do this.");
        return await RequireCampManagerAsync(season.CampId, cancellationToken);
    }

    public async Task<bool> IsCampsAdminAsync(Guid userId, CancellationToken cancellationToken) =>
        await systemRoles.IsUserAdminAsync(userId, cancellationToken)
        || await systemRoles.HasActiveRoleAsync(userId, CampsRoles.CampsAdmin, cancellationToken);
}
