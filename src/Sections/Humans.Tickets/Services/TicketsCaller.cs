using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Tickets.Contracts;

namespace Humans.Tickets.Services;

/// <summary>Who the caller is to Tickets: Admin, Tickets Admin, or a signed-in person.</summary>
internal sealed class TicketsCaller(ICurrentUserContext caller, ISystemRoleService roles)
{
    public Guid? UserId => caller.UserId;

    /// <summary>The caller, when they hold Tickets Admin or Admin.</summary>
    public async Task<Guid> RequireTicketsAdminAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await roles.IsUserAdminAsync(userId, ct) && !await roles.HasActiveRoleAsync(userId, TicketsRoles.TicketsAdmin, ct))
            throw new AccessDeniedException("Only Tickets Admin or Admin does this.");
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
