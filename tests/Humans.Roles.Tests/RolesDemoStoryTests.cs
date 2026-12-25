using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Constants;
using Humans.Google.Contracts;
using Humans.Permissions.Contracts;
using Humans.Roles.Contracts;
using Humans.Roles.Data;
using Humans.Roles.Services;
using Humans.Roles.Services.Demo;
using Humans.Users.Contracts;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Roles.Tests;

public sealed class RolesDemoStoryTests
{
    private const string Team = "Team";

    private readonly FakeDemoWorld _world = new();
    private readonly IGoogleGroupSync _groups = Substitute.For<IGoogleGroupSync>();
    private readonly RoleService _roles;
    private readonly RolesDemoStory _story;

    public RolesDemoStoryTests()
    {
        var nodes = new List<OwnerNode>();
        foreach (var slug in new[] { "gate", "power", "site-operations", "participant-wellness", "ice-and-water", "production-logistics" })
        {
            nodes.Add(new OwnerNode(Guid.NewGuid(), null, IsActive: true, IsSystem: false));
            _world.Add($"teams:team:{slug}", nodes[^1].Id);
        }

        var kind = Substitute.For<IOwnerKind>();
        kind.Kind.Returns(Team);
        kind.GetOwnersAsync(Arg.Any<CancellationToken>()).Returns(nodes);
        var section = Substitute.For<IRoleOwner>();
        section.Kind.Returns(Team);
        section.EnsureMemberAsync(default, default, default, default).ReturnsForAnyArgs((string?)null);
        var permissions = Substitute.For<ISectionPermissions>();
        permissions.Permissions.Returns([new Permission(
            "Shifts.Manage", "Manage shifts", "", [Team], TopLevelOnly: false, AdminRoles: [], typeof(RolesResource))]);
        var systemRoles = Substitute.For<ISystemRoleService>();
        systemRoles.GetActiveForUserAsync(_world.ActorUserId, Arg.Any<CancellationToken>()).Returns([new SystemRoleSnapshot(RoleNames.Admin, null)]);
        var users = Substitute.For<IUserService>();
        users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => UserFixtures.MakeUserInfo(call.Arg<Guid>()));
        _roles = new RoleService(
            new RoleRepository(new TestDbContextFactory<RolesDbContext>(TestDbOptions.InMemory<RolesDbContext>()),
                NullLogger<RoleRepository>.Instance),
            [kind], [section], [permissions], [], systemRoles, users, Substitute.For<IAuditLogService>(), _groups,
            new FakeClock(Instant.FromUtc(2027, 1, 10, 12, 0)), Substitute.For<IStringLocalizer<RolesResource>>(),
            Substitute.For<IStringLocalizerFactory>(), new FakeCurrentUserContext(), NullLogger<RoleService>.Instance);
        _story = new RolesDemoStory(_roles, _roles);
    }

    [HumansFact]
    public async Task Tell_DemoTeams_ShowsEveryState()
    {
        await _story.TellAsync(_world, CancellationToken.None);

        var roles = await _roles.GetRolesAsync();
        roles.Select(r => r.Period).Distinct().Should().BeEquivalentTo(Enum.GetValues<RolePeriod>());
        roles.Select(OpenPriority).Distinct().Should().BeEquivalentTo(
            [SlotPriority.Critical, SlotPriority.Important, SlotPriority.NiceToHave, SlotPriority.None, (SlotPriority?)null]);
        roles.Should().Contain(r => r.Holders.Count > 0 && r.OpenCount > 0).And.ContainSingle(r => !r.IsPublic)
            .And.ContainSingle(r => r.CustomSlug != null).And.ContainSingle(r => r.PermissionKeys.Count > 0)
            .And.Contain(r => r.Description == null && r.EstimatedHours == null);
        await _groups.DidNotReceiveWithAnyArgs().RequestSyncAsync(default!);
    }

    [HumansFact]
    public async Task Tell_Twice_ChangesNothing()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var before = await _roles.GetRolesAsync();
        var made = _world.Created.Count;

        await _story.TellAsync(_world, CancellationToken.None);

        _world.Created.Should().HaveCount(made);
        (await _roles.GetRolesAsync()).Should().BeEquivalentTo(before);
    }

    [HumansFact]
    public async Task Retire_ToldStory_DeletesItsRoles()
    {
        await _story.TellAsync(_world, CancellationToken.None);
        var deleted = new List<Guid>();
        // The in-memory database cannot run the repository's delete.
        var writes = Substitute.For<IRoleDemoWrites>();
        writes.DeleteAsync(Arg.Do<Guid>(deleted.Add), _world.ActorUserId, Arg.Any<CancellationToken>()).Returns(new RoleResult());

        await new RolesDemoStory(_roles, writes).RetireAsync(_world, CancellationToken.None);

        deleted.Should().BeEquivalentTo((await _roles.GetRolesAsync()).Select(r => r.Id));
        _world.Ended.Should().HaveSameCount(_world.Created).And.OnlyContain(e => e.Value == null);
    }

    /// <summary>The first open place's priority, null when the role is full.</summary>
    private static SlotPriority? OpenPriority(RoleInfo role) =>
        role.OpenCount == 0 ? null : role.Priorities[Enumerable.Range(0, role.SlotCount).First(s => role.Holders.All(h => h.Slot != s))];
}
