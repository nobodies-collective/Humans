using Humans.Auth.Contracts;
using Humans.Base.Authorization;

namespace Humans.Backdoor.Services;

/// <summary>
/// Who sees and manages keys and connections: the owner manages their own; Board and Admin see all; Admin manages
/// all.
/// </summary>
internal sealed class BackdoorCaller(ICurrentUserContext caller, ISystemRoleService roles)
{
    /// <summary>The caller when they own <paramref name="ownerUserId"/>'s row or are an Admin; null otherwise.</summary>
    public Task<Guid?> GetManagerOfAsync(Guid ownerUserId, CancellationToken ct = default) =>
        GetManagerOfAsync(ownerUserId, caller.UserId, ct);

    internal async Task<Guid?> GetManagerOfAsync(Guid ownerUserId, Guid? actorUserId, CancellationToken ct) =>
        actorUserId is { } userId && (userId == ownerUserId || await roles.IsUserAdminAsync(userId, ct))
            ? userId
            : null;

    /// <summary>The caller, whether they see every row, and whether they manage every row.</summary>
    public async Task<(Guid? UserId, bool SeesAll, bool ManagesAll)> GetViewerAsync(CancellationToken ct = default)
    {
        if (caller.UserId is not { } userId)
            return (null, false, false);
        var isAdmin = await roles.IsUserAdminAsync(userId, ct);
        return (userId, isAdmin || await roles.IsUserBoardMemberAsync(userId, ct), isAdmin);
    }
}
