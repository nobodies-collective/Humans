using Humans.Base.Authorization;
using Humans.Roles.Contracts;

namespace Humans.Camps.Tests.Infrastructure;

/// <summary>Roles held in memory, as Roles keeps them for the camps.</summary>
internal sealed class FakeRoles : IRoleService, IRoleWrite, IRoleSeeding
{
    private readonly List<RoleInfo> _roles = [];

    public Task<IReadOnlyList<RoleInfo>> GetRolesAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<RoleInfo>>([.. _roles]);

    public Task<RoleResult> CreateAsync(Owner owner, RoleInput input, CancellationToken ct = default)
    {
        var role = new RoleInfo(
            Guid.NewGuid(), owner, input.Name, "role", null, input.Description, input.SlotCount, input.Priorities, input.SortOrder,
            input.Period, null, input.IsPublic, input.IsCoordinator, [], []);
        _roles.Add(role);
        return Task.FromResult(new RoleResult(role));
    }

    public Task<RoleResult> UpdateAsync(Guid roleId, RoleInput input, CancellationToken ct = default)
    {
        var index = _roles.FindIndex(r => r.Id == roleId);
        _roles[index] = _roles[index] with
        {
            Name = input.Name,
            Description = input.Description,
            SlotCount = input.SlotCount,
            Priorities = input.Priorities,
            SortOrder = input.SortOrder,
        };
        return Task.FromResult(new RoleResult(_roles[index]));
    }

    public Task<RoleResult> AssignAsync(Guid roleId, Guid userId, CancellationToken ct = default)
    {
        var index = _roles.FindIndex(r => r.Id == roleId);
        var role = _roles[index];
        _roles[index] = role with { Holders = [.. role.Holders, new RoleHolder(userId, role.Holders.Count)] };
        return Task.FromResult(new RoleResult(_roles[index]));
    }

    public Task LeaveAsync(Owner owner, CancellationToken ct = default) => throw new NotSupportedException();

    public Task RemoveAsync(Owner owner, Guid userId, CancellationToken ct = default)
    {
        for (var i = 0; i < _roles.Count; i++)
        {
            if (_roles[i].Owner == owner)
                _roles[i] = _roles[i] with { Holders = [.. _roles[i].Holders.Where(h => h.UserId != userId)] };
        }

        return Task.CompletedTask;
    }

    public async Task SeedCoordinatorsAsync(Owner owner, IReadOnlyList<Guid> userIds, CancellationToken ct = default)
    {
        var role = _roles.Find(r => r.Owner == owner && r.IsCoordinator)
            ?? (await CreateAsync(owner, new RoleInput("Coordinator", null, null, userIds.Count, [], 0, RolePeriod.YearRound, null, true, true, []), ct)).Role!;
        foreach (var userId in userIds.Where(id => role.Holders.All(h => h.UserId != id)))
            await AssignAsync(role.Id, userId, ct);
    }
}
