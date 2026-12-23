using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Tickets.Contracts;

namespace Humans.Campaigns.Services;

/// <summary>Admin runs campaigns; a Tickets Admin may also generate their discount codes.</summary>
internal sealed class CampaignsCaller(ICurrentUserContext caller, ISystemRoleService roles)
{
    public async Task<Guid> RequireAdminAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await roles.IsUserAdminAsync(userId, ct))
            throw new AccessDeniedException("Only an Admin does this.");
        return userId;
    }

    public async Task<Guid> RequireTicketsAdminAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await roles.IsUserAdminAsync(userId, ct) && !await roles.HasActiveRoleAsync(userId, TicketsRoles.TicketsAdmin, ct))
            throw new AccessDeniedException("Only an Admin or a Tickets Admin does this.");
        return userId;
    }
}
