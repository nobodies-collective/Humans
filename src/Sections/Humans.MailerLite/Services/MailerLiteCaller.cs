using Humans.Auth.Contracts;
using Humans.Base.Authorization;

namespace Humans.MailerLite.Services;

/// <summary>Who the caller is to MailerLite: a signed-in Admin, or the system's scheduled sync.</summary>
internal sealed class MailerLiteCaller(ICurrentUserContext caller, ISystemRoleService systemRoles)
{
    /// <summary>The caller, when they hold Admin.</summary>
    public async Task<Guid> RequireAdminAsync(CancellationToken ct)
    {
        var userId = caller.RequireUserId();
        if (!await systemRoles.IsUserAdminAsync(userId, ct))
            throw new AccessDeniedException("Only Admin does this.");
        return userId;
    }

    /// <summary>Null for a system caller, audited under its job name; otherwise as <see cref="RequireAdminAsync"/>.</summary>
    public async Task<Guid?> AdminOrSystemAsync(CancellationToken ct) =>
        caller.SystemName is null ? await RequireAdminAsync(ct) : null;
}
