using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Grants.Authorization;

namespace Humans.Grants.Services;

/// <summary>
/// Grants Admin or Admin changes every program; a program's managers issue, revoke and resend on it. Board only
/// reads, so it is never admitted here.
/// </summary>
internal sealed class GrantsCaller(ICurrentUserContext caller, ISystemRoleService roles)
{
    public async Task<Guid> RequireAdministratorAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await AdministersAsync(userId, ct))
            throw new AccessDeniedException("Only an Admin or a Grants Admin changes grant programs.");
        return userId;
    }

    public async Task<Guid> RequireManagerAsync(IEnumerable<Guid> managerIds, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!managerIds.Contains(userId) && !await AdministersAsync(userId, ct))
            throw new AccessDeniedException("Only this program's managers, a Grants Admin or an Admin act on its grants.");
        return userId;
    }

    private async Task<bool> AdministersAsync(Guid userId, CancellationToken ct) =>
        await roles.IsUserAdminAsync(userId, ct) || await roles.HasActiveRoleAsync(userId, GrantsRoles.GrantsAdmin, ct);
}
