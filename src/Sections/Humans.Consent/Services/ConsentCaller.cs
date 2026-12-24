using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Consent.Contracts;
using Humans.Users.Contracts;

namespace Humans.Consent.Services;

/// <summary>
/// Who may change legal documents (Board, Admin), review consent checks (Consent Admin, Board, Admin) and see or
/// change the hold list (Admin).
/// </summary>
internal sealed class ConsentCaller(ICurrentUserContext caller, IUserService users, ISystemRoleService roles)
{
    private Task<Guid> RequireUserIdAsync(CancellationToken ct) => RequireUserIdAsync(caller.UserId, ct);

    private async Task<Guid> RequireUserIdAsync(Guid? actorUserId, CancellationToken ct) =>
        actorUserId is { } id && (await users.GetUserInfoAsync(id, ct))?.Id is { } userId
            ? userId
            : throw new AccessDeniedException("Only a signed-in member does this.");

    public Task<Guid> RequireBoardOrAdminAsync(CancellationToken ct = default) =>
        RequireBoardOrAdminAsync(caller.UserId, ct);

    internal async Task<Guid> RequireBoardOrAdminAsync(Guid? actorUserId, CancellationToken ct)
    {
        var userId = await RequireUserIdAsync(actorUserId, ct);
        if (!await IsBoardOrAdminAsync(userId, ct))
            throw new AccessDeniedException("Only an Admin or the Board does this.");
        return userId;
    }

    public Task<Guid> RequireAdminAsync(CancellationToken ct = default) =>
        RequireAdminAsync(caller.UserId, ct);

    internal async Task<Guid> RequireAdminAsync(Guid? actorUserId, CancellationToken ct)
    {
        var userId = await RequireUserIdAsync(actorUserId, ct);
        if (!await roles.IsUserAdminAsync(userId, ct))
            throw new AccessDeniedException("Only an Admin does this.");
        return userId;
    }

    public async Task<Guid> RequireReviewerAsync(CancellationToken ct = default)
    {
        var userId = await RequireUserIdAsync(ct);
        if (!await IsBoardOrAdminAsync(userId, ct) && !await roles.HasActiveRoleAsync(userId, ConsentRoles.ConsentAdmin, ct))
            throw new AccessDeniedException("Only a Consent Admin, an Admin or the Board does this.");
        return userId;
    }

    private async Task<bool> IsBoardOrAdminAsync(Guid userId, CancellationToken ct) =>
        await roles.IsUserAdminAsync(userId, ct) || await roles.IsUserBoardMemberAsync(userId, ct);
}
