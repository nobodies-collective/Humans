using Humans.Base.Authorization;
using Humans.Roles.Contracts;
using NodaTime;

namespace Humans.Camps.Tests.Infrastructure;

/// <summary>Coordinator roles held in memory, as Roles keeps them for the camps.</summary>
internal sealed class FakeRoles(IClock clock) : IRoleService, IRoleWrite
{
    private readonly List<(Owner Owner, string Name, RoleHolder Holder)> _held = [];

    /// <summary>What the next lead write throws.</summary>
    public Exception? Failure { get; set; }

    public Task<IReadOnlyList<RoleInfo>> GetRolesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<RoleInfo>>(
        [
            .. _held.GroupBy(h => (h.Owner, h.Name)).Select(role => new RoleInfo(
                Guid.NewGuid(), role.Key.Owner, role.Key.Name, "role", null, null, role.Count(), [], 0,
                RolePeriod.YearRound, null, IsPublic: false, IsCoordinator: true, [], [.. role.Select(h => h.Holder)])),
        ]);

    public Task<bool> AddCoordinatorAsync(
        Owner owner, string ownerName, string roleName, Guid userId, Guid actorUserId, CancellationToken ct = default)
    {
        if (Failure is not null) throw Failure;
        if (_held.Exists(h => h.Owner == owner && h.Holder.UserId == userId)) return Task.FromResult(false);
        var holder = new RoleHolder(userId, _held.Count)
        {
            AssignmentId = Guid.NewGuid(),
            AssignedAt = clock.GetCurrentInstant(),
        };
        _held.Add((owner, roleName, holder));
        return Task.FromResult(true);
    }

    public Task RemoveAsync(Owner owner, Guid userId, Guid actorUserId, CancellationToken ct = default)
    {
        _held.RemoveAll(h => h.Owner == owner && h.Holder.UserId == userId);
        return Task.CompletedTask;
    }

    public Task DeleteAllAsync(Owner owner, Guid actorUserId, CancellationToken ct = default)
    {
        _held.RemoveAll(h => h.Owner == owner);
        return Task.CompletedTask;
    }
}
