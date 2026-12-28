using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Consent.Contracts;

namespace Humans.Consent.Services;

/// <summary>
/// Who may change legal documents (Board, Admin), review consent checks (Consent Admin, Board, Admin) and see or
/// change the hold list (Admin).
/// </summary>
internal sealed class ConsentCaller(ICurrentUserContext caller, ISystemRoleService roles)
{
    public async Task<Guid> RequireBoardOrAdminAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await IsBoardOrAdminAsync(userId, ct))
            throw new AccessDeniedException("Only an Admin or the Board does this.");
        return userId;
    }

    public async Task<Guid> RequireAdminAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await roles.IsUserAdminAsync(userId, ct))
            throw new AccessDeniedException("Only an Admin does this.");
        return userId;
    }

    public async Task<Guid> RequireReviewerAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await IsBoardOrAdminAsync(userId, ct) && !await roles.HasActiveRoleAsync(userId, ConsentRoles.ConsentAdmin, ct))
            throw new AccessDeniedException("Only a Consent Admin, an Admin or the Board does this.");
        return userId;
    }

    private async Task<bool> IsBoardOrAdminAsync(Guid userId, CancellationToken ct) =>
        await roles.IsUserAdminAsync(userId, ct) || await roles.IsUserBoardMemberAsync(userId, ct);
}
