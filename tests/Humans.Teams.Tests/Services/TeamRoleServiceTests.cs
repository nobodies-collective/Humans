using Humans.Roles.Contracts;
using Humans.Base.Interfaces;
using AwesomeAssertions;
using Humans.Auth.Contracts;
using Humans.Auth.Data;
using Humans.Auth.Domain;
using Humans.Auth.Services;
using Humans.Base.Constants;
using Humans.Email.Contracts;
using Humans.Google.Contracts;
using Humans.Google.Data;
using Humans.Google.Services;
using Humans.Teams.Contracts;
using Humans.Teams.Data;
using Humans.Teams.Domain;
using Humans.Teams.Tests.Infrastructure;
using Humans.Users.Contracts;
using Humans.Teams.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using SystemRoleService = Humans.Auth.Services.SystemRoleService;
using TeamService = Humans.Teams.Services.TeamService;

namespace Humans.Teams.Tests.Services;

public sealed class TeamRoleServiceTests : TeamsTestHarness
{
    private readonly FakeCurrentUserContext _caller = new();
    private readonly TeamService _service;
    private readonly ISystemTeamSync _systemTeamSync = Substitute.For<ISystemTeamSync>();
    private readonly IRoleWrite _roleWrite = Substitute.For<IRoleWrite>();
    private readonly IRoleService _roles = TestRoles.With();

    public TeamRoleServiceTests() : base(Instant.FromUtc(2026, 3, 11, 12, 0))
    {
        var systemRoleService = new SystemRoleService(
            new SystemRoleRepository(AuthDbFactory),
            Substitute.For<IUserService>(),
            AuditLog,
            Notifier,
            new CachingSystemRoleService(
                Substitute.For<IServiceScopeFactory>(), Clock,
                NullLogger<CachingSystemRoleService>.Instance),
            new RoleCatalog(new RoleDefinition[]
            {
                new(RoleNames.Admin, "Admin", "", ""),
                new(RoleNames.Board, "Board", "", ""),
                new(TeamsRoles.TeamsAdmin, "Teams Admin", "", ""),
            }),
            Clock,
            NullLogger<SystemRoleService>.Instance,
            Substitute.For<Humans.Base.Authorization.ICurrentUserContext>(),
            []);
        var teamResourceService = Substitute.For<ITeamResourceService>();
        teamResourceService
            .GetTeamResourceSummariesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, TeamResourceSummary>());
        var userService = NewDbBackedUserService();
        var googleOutboxService = new GoogleSyncOutboxService(
            new GoogleSyncOutboxRepository(GoogleDbFactory));
        var serviceProvider = new ServiceLocatorBuilder()
            .With<ITeamManagement>()
            .With<ISystemRoleService>(systemRoleService)
            .With<IEmailService>()
            .With(_systemTeamSync)
            .With(_roleWrite)
            .With(_roles)
            .With<IGoogleSyncOutboxService>(googleOutboxService)
            .With(teamResourceService)
            .With(userService)
            .With(userService)
            .Build();
        _service = new TeamService(
            new TeamRepository(TeamsDbFactory),
            AuditLog,
            Notifier,
            TestTeamPermissions.Create(systemRoleService, () => _service!, _caller), systemRoleService, _caller,
            serviceProvider,
            new InMemoryFileStorage(),
            Clock,
            NullLogger<TeamService>.Instance);
    }

    [HumansFact]
    public async Task LeaveTeamAsync_Member_RemovesTheirRoles()
    {
        var admin = SeedUser("Admin");
        SeedAdminRole(admin);
        var team = SeedTeam("Test Team");
        var user = SeedUser("User");
        var member = SeedMember(team, user);
        await SaveAllAsync();

        await _service.As(_caller, user.Id).LeaveTeamAsync(team.Id);

        // The service persists through its own context; clear the tracker to re-read from the store.
        ClearAllTrackers();

        var memberInDb = await TeamsDb.TeamMembers.AsNoTracking().FirstOrDefaultAsync(m => m.Id == member.Id);
        memberInDb!.LeftAt.Should().NotBeNull();
        await _roleWrite.Received(1).RemoveAsync(TeamOwner.Of(team.Id), user.Id, user.Id, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task RevokeAllMembershipsAsync_RemovesTheirRolesOnEveryTeam()
    {
        var user = SeedUser("User");
        var first = SeedTeam("First");
        var second = SeedTeam("Second");
        SeedMember(first, user);
        SeedMember(second, user);
        await SaveAllAsync();

        await _service.RevokeAllMembershipsAsync(user.Id);

        await _roleWrite.Received(1).RemoveAsync(TeamOwner.Of(first.Id), user.Id, user.Id, Arg.Any<CancellationToken>());
        await _roleWrite.Received(1).RemoveAsync(TeamOwner.Of(second.Id), user.Id, user.Id, Arg.Any<CancellationToken>());
    }

    private TeamMember SeedMember(Team team, User user)
    {
        var member = new TeamMember
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            UserId = user.Id,
            Role = TeamMemberRole.Member,
            JoinedAt = Clock.GetCurrentInstant(),
        };
        TeamsDb.TeamMembers.Add(member);
        return member;
    }

    private void SeedAdminRole(User user)
    {
        AuthDb.SystemRoles.Add(new SystemRole
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            RoleName = RoleNames.Admin,
            ValidFrom = Clock.GetCurrentInstant() - Duration.FromDays(1),
            CreatedAt = Clock.GetCurrentInstant(),
            CreatedByUserId = user.Id,
        });
        AuthDb.SaveChanges();
    }
}
