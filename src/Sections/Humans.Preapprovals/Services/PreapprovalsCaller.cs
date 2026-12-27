using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Finance.Contracts;

namespace Humans.Preapprovals.Services;

/// <summary>
/// Who may do what to a program: Admin and FinanceAdmin administer and manage every program; its managers manage
/// it; the Board views every program and changes nothing.
/// </summary>
internal sealed class PreapprovalsCaller(ICurrentUserContext caller, ISystemRoleService roles)
{
    public async Task<bool> CanAdministerAsync(CancellationToken ct = default) =>
        caller.UserId is { } userId && await AdministersAsync(userId, ct);

    public async Task<bool> CanManageAsync(IReadOnlyCollection<Guid> managerUserIds, CancellationToken ct = default) =>
        caller.UserId is { } userId && await ManagesAsync(userId, managerUserIds, ct);

    public async Task<bool> CanViewAsync(IReadOnlyCollection<Guid> managerUserIds, CancellationToken ct = default) =>
        caller.UserId is { } userId
        && (await ManagesAsync(userId, managerUserIds, ct) || await roles.IsUserBoardMemberAsync(userId, ct));

    public async Task<Guid> RequireAdministratorAsync(CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await AdministersAsync(userId, ct))
            throw new AccessDeniedException("Only an Admin or a Finance Admin does this.");
        return userId;
    }

    public async Task<Guid> RequireManagerAsync(IReadOnlyCollection<Guid> managerUserIds, CancellationToken ct = default)
    {
        var userId = caller.RequireUserId();
        if (!await ManagesAsync(userId, managerUserIds, ct))
            throw new AccessDeniedException("Only a manager of this program, an Admin or a Finance Admin does this.");
        return userId;
    }

    private async Task<bool> ManagesAsync(Guid userId, IReadOnlyCollection<Guid> managerUserIds, CancellationToken ct) =>
        managerUserIds.Contains(userId) || await AdministersAsync(userId, ct);

    private async Task<bool> AdministersAsync(Guid userId, CancellationToken ct) =>
        await roles.IsUserAdminAsync(userId, ct) || await roles.HasActiveRoleAsync(userId, FinanceRoles.FinanceAdmin, ct);
}
