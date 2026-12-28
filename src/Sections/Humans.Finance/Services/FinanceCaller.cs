using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Finance.Contracts;

namespace Humans.Finance.Services;

/// <summary>Who the caller is to Finance: Admin, Finance Admin, or neither.</summary>
internal sealed class FinanceCaller(ICurrentUserContext caller, ISystemRoleService roles)
{
    /// <summary>The caller, when they hold Finance Admin or Admin.</summary>
    public async Task<Guid> RequireFinanceAdminAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await roles.IsUserAdminAsync(userId, ct) && !await roles.HasActiveRoleAsync(userId, FinanceRoles.FinanceAdmin, ct))
            throw new AccessDeniedException("Only Finance Admin or Admin does this.");
        return userId;
    }

    /// <summary>The caller, when they hold Admin.</summary>
    public async Task<Guid> RequireAdminAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await roles.IsUserAdminAsync(userId, ct))
            throw new AccessDeniedException("Only Admin does this.");
        return userId;
    }
}
