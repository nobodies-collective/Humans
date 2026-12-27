using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Events.Contracts;

namespace Humans.Events.Services;

/// <summary>Who the caller is to Events: an Events Admin (or Admin), or anyone else.</summary>
internal sealed class EventsCaller(ICurrentUserContext caller, ISystemRoleService systemRoles)
{
    /// <summary>The caller, when they hold Events Admin or Admin.</summary>
    public Task<Guid> RequireManagerAsync(CancellationToken ct) =>
        RequireManagerAsync(caller.RequireUserId(), ct);

    internal async Task<Guid> RequireManagerAsync(Guid userId, CancellationToken ct)
    {
        if (!await IsManagerAsync(userId, ct))
            throw new AccessDeniedException("Only Events Admin or Admin does this.");
        return userId;
    }

    public async Task<bool> IsManagerAsync(CancellationToken ct) =>
        caller.UserId is { } userId && await IsManagerAsync(userId, ct);

    private async Task<bool> IsManagerAsync(Guid userId, CancellationToken ct) =>
        await systemRoles.IsUserAdminAsync(userId, ct)
        || await systemRoles.HasActiveRoleAsync(userId, EventsRoles.EventsAdmin, ct);
}
