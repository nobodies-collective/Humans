using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Users.Contracts;

namespace Humans.Governance.Services;

/// <summary>
/// Who the caller is to Governance. Every rule reads Auth's role cache, never claims; a system caller holds no role.
/// </summary>
internal sealed class GovernanceCaller(ICurrentUserContext caller, IUserService users, ISystemRoleService roles)
{
    /// <summary>The caller's account, the survivor for a merged-away cookie; null for the system or nobody.</summary>
    public async Task<Guid?> GetUserIdAsync(CancellationToken ct = default) =>
        caller.UserId is { } id ? (await users.GetUserInfoAsync(id, ct))?.Id : null;

    public async Task<Guid> RequireUserIdAsync(CancellationToken ct = default) =>
        await GetUserIdAsync(ct) ?? throw new AccessDeniedException("Only a signed-in member does this.");

    public async Task<bool> IsBoardOrAdminAsync(CancellationToken ct = default) =>
        await GetUserIdAsync(ct) is { } userId && await IsBoardOrAdminAsync(userId, ct);

    public async Task<Guid> RequireBoardOrAdminAsync(CancellationToken ct = default)
    {
        var userId = await RequireUserIdAsync(ct);
        return await IsBoardOrAdminAsync(userId, ct)
            ? userId : throw new AccessDeniedException("Only Board or Admin does this.");
    }

    /// <summary>Board, Admin, or a system caller: the demo story runs as a job and looks up what it made.</summary>
    public async Task RequireAdminViewAsync(CancellationToken ct = default)
    {
        if (caller.SystemName is null)
            await RequireBoardOrAdminAsync(ct);
    }

    public async Task<Guid> RequireAdminAsync(CancellationToken ct = default)
    {
        var userId = await RequireUserIdAsync(ct);
        return await roles.IsUserAdminAsync(userId, ct)
            ? userId : throw new AccessDeniedException("Only Admin does this.");
    }

    /// <summary>Board only: an Admin who is not on the Board has no Board vote.</summary>
    public async Task<Guid> RequireBoardMemberAsync(CancellationToken ct = default)
    {
        var userId = await RequireUserIdAsync(ct);
        return await roles.IsUserBoardMemberAsync(userId, ct)
            ? userId : throw new AccessDeniedException("Only a Board member does this.");
    }

    /// <summary>
    /// Users Admin or Admin. The Board itself is left out: it is a governance body, not an operator, so it does not
    /// choose who sits on it (Peter, 2026-10-22).
    /// </summary>
    public async Task<Guid> RequireSeatManagerAsync(CancellationToken ct = default)
    {
        var userId = await RequireUserIdAsync(ct);
        return await roles.IsUserAdminAsync(userId, ct) || await roles.HasActiveRoleAsync(userId, UsersRoles.UsersAdmin, ct)
            ? userId : throw new AccessDeniedException("Only Users Admin or Admin does this.");
    }

    private async Task<bool> IsBoardOrAdminAsync(Guid userId, CancellationToken ct) =>
        await roles.IsUserAdminAsync(userId, ct) || await roles.IsUserBoardMemberAsync(userId, ct);
}
