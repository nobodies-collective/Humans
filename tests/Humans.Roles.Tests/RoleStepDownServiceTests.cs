using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Configuration;
using Humans.Base.Interfaces;
using Humans.Email.Contracts;
using Humans.Google.Contracts;
using Humans.Permissions.Contracts;
using Humans.Roles.Contracts;
using Humans.Roles.Data;
using Humans.Roles.Domain;
using Humans.Roles.Services;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using Xunit;

namespace Humans.Roles.Tests;

/// <summary>The real services, cache and repository together: the rules span them.</summary>
public sealed class RoleStepDownServiceTests : IDisposable
{
    private static readonly LocalDate Today = new(2027, 1, 4);
    private static readonly LeavingNote Written = new("The generator order", null, null, null);

    private readonly Guid _power = Guid.NewGuid();
    private readonly Guid _lights = Guid.NewGuid();
    private readonly Guid _camp = Guid.NewGuid();
    private readonly Guid _ana = Guid.NewGuid();
    private readonly Guid _bo = Guid.NewGuid();
    private readonly Guid _lead = Guid.NewGuid();
    private readonly Guid _rolesAdmin = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly FakeCurrentUserContext _caller = new();
    private readonly FakeClock _clock = new(Instant.FromUtc(2027, 1, 4, 12, 0));
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly List<EmailMessage> _sent = [];
    private readonly DbContextOptions<RolesDbContext> _options = TestDbOptions.InMemory<RolesDbContext>();
    private readonly ServiceProvider _provider;

    public RoleStepDownServiceTests()
    {
        var kind = Substitute.For<IOwnerKind>();
        kind.Kind.Returns("Team");
        kind.GetOwnersAsync(Arg.Any<CancellationToken>()).Returns(
            [new OwnerNode(_power, null, IsActive: true, IsSystem: false), new OwnerNode(_lights, _power, IsActive: true, IsSystem: false)]);
        var owner = Substitute.For<IRoleOwner>();
        owner.Kind.Returns("Team");
        owner.ListAsync(Arg.Any<CancellationToken>()).Returns(
            [new RoleOwnerInfo(_power, "power", "Power", false, "/Teams/power"), new RoleOwnerInfo(_lights, "lights", "Lights", false, "/Teams/lights")]);
        owner.EnsureMemberAsync(default, default, default).ReturnsForAnyArgs((string?)null);
        var campKind = Substitute.For<IOwnerKind>();
        campKind.Kind.Returns("Camp");
        campKind.GetOwnersAsync(Arg.Any<CancellationToken>()).Returns([new OwnerNode(_camp, null, IsActive: true, IsSystem: false)]);
        var campOwner = Substitute.For<IRoleOwner>();
        campOwner.Kind.Returns("Camp");
        campOwner.ListAsync(Arg.Any<CancellationToken>()).Returns([new RoleOwnerInfo(_camp, "stars", "Stars", false, "/Barrios/stars")]);
        var systemRoles = Substitute.For<ISystemRoleService>();
        systemRoles.GetActiveForUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call =>
            call.Arg<Guid>() == _rolesAdmin ? [new SystemRoleSnapshot(RolesSystemRoles.RolesAdmin, null)] : []);
        systemRoles.GetActiveUserIdsInRoleAsync(RolesSystemRoles.RolesAdmin, Arg.Any<CancellationToken>()).Returns([_rolesAdmin]);
        var users = Substitute.For<IUserService>();
        users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call => UserFixtures.MakeUserInfo(call.Arg<Guid>()));
        var email = Substitute.For<IEmailService>();
        email.SendAsync(Arg.Do<EmailMessage>(_sent.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var localizer = Substitute.For<IStringLocalizer<RolesResource>>();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        var zone = Substitute.For<IOrgTimeZone>();
        zone.Zone.Returns(DateTimeZone.Utc);

        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<IRoleRepository>(new RoleRepository(new TestDbContextFactory<RolesDbContext>(_options), NullLogger<RoleRepository>.Instance));
        services.AddSingleton(kind);
        services.AddSingleton(owner);
        services.AddSingleton(campKind);
        services.AddSingleton(campOwner);
        services.AddSingleton(systemRoles);
        services.AddSingleton(users);
        services.AddSingleton(email);
        services.AddSingleton(localizer);
        services.AddSingleton(zone);
        services.AddSingleton(_audit);
        services.AddSingleton(Substitute.For<IGoogleGroupSync>());
        services.AddSingleton(Substitute.For<IStringLocalizerFactory>());
        services.AddSingleton<IClock>(_clock);
        services.AddSingleton<ICurrentUserContext>(_caller);
        services.AddSingleton(Options.Create(new EmailSettings()));
        services.AddSingleton<RolesEmails>();
        services.AddScoped<IRoleStepDownService, RoleStepDownService>();
        services.AddKeyedScoped<IRoleManagementService, RoleService>(CachingRoleService.InnerServiceKey);
        services.AddSingleton<CachingRoleService>();
        services.AddSingleton<IRoleManagementService>(sp => sp.GetRequiredService<CachingRoleService>());
        _provider = services.BuildServiceProvider();
    }

    public void Dispose() => _provider.Dispose();

    private IRoleStepDownService StepDowns => _provider.GetRequiredService<IRoleStepDownService>();

    private CachingRoleService Roles => _provider.GetRequiredService<CachingRoleService>();

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StepDownAsync_Today_FreesOnlyThatRole(bool coordinator)
    {
        var role = await SeedAsync("Contact point", coordinator, 1, _ana);
        var other = await SeedAsync("Reporter", false, 1, _ana);

        (await As(_ana).StepDownAsync(role, Today, null)).Succeeded.Should().BeTrue();

        (await HoldersAsync(role)).Should().BeEmpty();
        (await HoldersAsync(other)).Should().Equal(_ana);
    }

    [HumansFact]
    public async Task StepDownAsync_NotHolder_IsRefused()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        var result = await As(_lead).StepDownAsync(role, Today, null);

        result.Refusal.Should().Be("Roles_Refusal_NotYours");
        (await HoldersAsync(role)).Should().Equal(_ana);
    }

    [HumansFact]
    public async Task StepDownAsync_CampRole_IsRefused()
    {
        var role = await SeedAsync("Camp Lead", true, 1, [_ana], _camp, "Camp");

        var result = await As(_ana).StepDownAsync(role, Today, null);

        result.Refusal.Should().Be("Roles_Refusal_TeamRolesOnly");
        (await HoldersAsync(role)).Should().Equal(_ana);
    }

    [HumansTheory]
    [InlineData(-1)]
    [InlineData(60)]
    public async Task StepDownAsync_DateOutOfRange_IsRefused(int days)
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        (await As(_ana).StepDownAsync(role, Today.PlusDays(days), null)).Refusal.Should().Be("Roles_Refusal_StopDate");
    }

    [HumansFact]
    public async Task StepDownAsync_Twice_IsRefused()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null);

        (await As(_ana).StepDownAsync(role, Today, null)).Refusal.Should().Be("Roles_Refusal_AlreadySteppingDown");
    }

    [HumansFact]
    public async Task RunDailyAsync_LastDayCome_FreesTheRole()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(role, Today.PlusDays(3), null);

        _clock.AdvanceDays(2);
        await RunJobAsync();
        (await HoldersAsync(role)).Should().Equal(_ana);
        _clock.AdvanceDays(1);
        await RunJobAsync();

        (await HoldersAsync(role)).Should().BeEmpty();
        (await MineAsync(_ana)).Task.Should().Be(StepDownTask.WriteNote);
    }

    [HumansFact]
    public async Task KeepRoleAsync_BeforeLastDay_JobLeavesTheRole()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        var id = (await As(_ana).StepDownAsync(role, Today.PlusDays(3), null)).StepDownId!.Value;

        (await As(_ana).KeepRoleAsync(id)).Succeeded.Should().BeTrue();
        _clock.AdvanceDays(5);
        await RunJobAsync();

        (await HoldersAsync(role)).Should().Equal(_ana);
        (await As(_ana).GetStepDownsAsync()).Should().BeEmpty();
    }

    [HumansFact]
    public async Task RunDailyAsync_UnwrittenNote_RemindsTwice()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(role, Today, null);
        _sent.Clear();

        for (var day = 0; day < 30; day++)
        {
            _clock.AdvanceDays(1);
            await RunJobAsync();
        }

        _sent.Should().HaveCount(2).And.OnlyContain(m => m.UserId == _ana && m.TemplateName == "role_leaving_note_reminder");
    }

    [HumansFact]
    public async Task AssignAsync_FirstNewHolder_BothAreInvitedOnce()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana);
        await SeedAsync("Coordinator", true, 1, _lead);
        var id = (await As(_ana).StepDownAsync(role, Today, null)).StepDownId!.Value;
        await As(_ana).SaveNoteAsync(id, Written, finish: true);
        (await MineAsync(_ana)).Task.Should().BeNull("nobody has the role yet");
        _sent.Clear();

        _caller.AsUser(_lead);
        await Roles.AssignAsync(role, _bo);
        await Roles.AssignAsync(role, _stranger);

        _sent.Select(m => m.UserId).Should().BeEquivalentTo([_ana, _bo]);
        (await MineAsync(_ana)).Task.Should().Be(StepDownTask.TalkToNext);
        (await MineAsync(_bo)).Task.Should().Be(StepDownTask.TalkToPrevious);
    }

    [HumansTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CompleteStepDownAsync_EitherSide_ClearsBothDashboards(bool byAuthor)
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        var id = (await As(_ana).StepDownAsync(role, Today, null)).StepDownId!.Value;
        await As(_ana).SaveNoteAsync(id, Written, finish: true);

        (await As(byAuthor ? _ana : _bo).CompleteStepDownAsync(id)).Succeeded.Should().BeTrue();

        (await MineAsync(_ana)).Task.Should().BeNull();
        (await MineAsync(_bo)).Task.Should().BeNull();
    }

    [HumansFact]
    public async Task CompleteStepDownAsync_NoteNotWritten_NextPersonIsRefused()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        var id = (await As(_ana).StepDownAsync(role, Today, null)).StepDownId!.Value;

        (await As(_bo).CompleteStepDownAsync(id)).Refusal.Should().Be("Roles_Refusal_NoLeavingNote");
    }

    [HumansFact]
    public async Task DeclineTalkAsync_ByAuthor_NextPersonKeepsTheNote()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        var id = (await As(_ana).StepDownAsync(role, Today, null)).StepDownId!.Value;
        await As(_ana).SaveNoteAsync(id, Written, finish: true);

        await As(_ana).DeclineTalkAsync(id);

        (await MineAsync(_ana)).Task.Should().BeNull();
        (await MineAsync(_bo)).Task.Should().Be(StepDownTask.TalkToPrevious);
    }

    [HumansFact]
    public async Task SaveNoteAsync_FinishWithoutAnswers_IsRefused()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        var id = (await As(_ana).StepDownAsync(role, Today, null)).StepDownId!.Value;

        (await As(_ana).SaveNoteAsync(id, new(" ", null, null, null), finish: true)).Refusal.Should().Be("Roles_Refusal_EmptyNote");
        (await MineAsync(_ana)).Task.Should().Be(StepDownTask.WriteNote);
    }

    [HumansFact]
    public async Task Writes_AnotherPerson_AreRefused()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        var id = (await As(_ana).StepDownAsync(role, Today.PlusDays(3), null)).StepDownId!.Value;

        var refusals = new[]
        {
            await As(_stranger).SaveNoteAsync(id, Written, finish: true),
            await As(_stranger).KeepRoleAsync(id),
            await As(_stranger).DeclineTalkAsync(id),
            await As(_stranger).CompleteStepDownAsync(id),
        };

        refusals.Should().OnlyContain(r => r.Refusal == "Roles_Refusal_NoLeavingNote");
    }

    [HumansFact]
    public async Task GetStepDownsAsync_Reader_SeesOnlyWhatTheyMay()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        await As(_ana).StepDownAsync(role, Today, _stranger);

        (await MineAsync(_ana)).SuggestedUserId.Should().Be(_stranger);
        (await MineAsync(_lead)).SuggestedUserId.Should().Be(_stranger);
        (await MineAsync(_bo)).SuggestedUserId.Should().BeNull();
        (await As(_stranger).GetStepDownsAsync()).Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetStepDownsAsync_CoCoordinator_MayNotCloseIt()
    {
        var role = await SeedAsync("Coordinator", true, 2, _ana, _lead);
        var id = (await As(_ana).StepDownAsync(role, Today, null)).StepDownId!.Value;

        (await MineAsync(_lead)).CanClose.Should().BeFalse();
        (await As(_lead).CompleteStepDownAsync(id)).Succeeded.Should().BeFalse();
        (await As(_rolesAdmin).CompleteStepDownAsync(id)).Succeeded.Should().BeTrue();
    }

    [HumansFact]
    public async Task StepDownAsync_CoordinatorRole_TellsEveryoneConcerned()
    {
        var role = await SeedAsync("Coordinator", true, 2, _ana, _lead);

        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null);

        _sent.Select(m => m.UserId).Should().BeEquivalentTo([_rolesAdmin, _lead]);
    }

    [HumansFact]
    public async Task StepDownAsync_SubTeamWithoutCoordinator_TellsParentsCoordinator()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Lamp keeper", false, 1, [_ana], _lights);

        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null);

        _sent.Should().ContainSingle().Which.UserId.Should().Be(_lead);
    }

    [HumansFact]
    public async Task StepDownAsync_OnlyCoordinatorIsLeaving_TellsRolesAdmin()
    {
        await SeedAsync("Coordinator", true, 1, _ana);
        var role = await SeedAsync("Contact point", false, 1, _ana);

        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null);

        _sent.Should().ContainSingle().Which.UserId.Should().Be(_rolesAdmin);
    }

    [HumansFact]
    public async Task LeaveAsync_SeveralRoles_OpensOneNoteEach()
    {
        var pending = await SeedAsync("Coordinator", true, 1, _ana);
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(pending, Today.PlusDays(14), null);

        _caller.AsUser(_ana);
        await Roles.LeaveAsync(new Owner("Team", _power));

        (await HoldersAsync(pending)).Should().BeEmpty();
        (await HoldersAsync(role)).Should().BeEmpty();
        var stepDowns = await As(_ana).GetStepDownsAsync();
        stepDowns.Select(h => h.Role.Id).Should().BeEquivalentTo([pending, role]);
        stepDowns.Should().OnlyContain(h => h.HasLeft);
    }

    [HumansFact]
    public async Task RemoveAsync_ByOthers_OpensNoNote()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        _caller.AsUser(_lead);
        await Roles.RemoveAsync(new Owner("Team", _power), _ana);

        (await HoldersAsync(role)).Should().BeEmpty();
        (await As(_ana).GetStepDownsAsync()).Should().BeEmpty();
    }

    [HumansFact]
    public async Task AssignAsync_RoleTakenBack_EndsOwnStepDown()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(role, Today, null);

        _caller.AsUser(_rolesAdmin);
        await Roles.AssignAsync(role, _ana);

        (await MineAsync(_ana)).State.Should().Be(StepDownState.Done);
        (await As(_ana).StepDownAsync(role, Today, null)).Succeeded.Should().BeTrue();
    }

    [HumansFact]
    public async Task EraseForUserAsync_Mentions_AreGone()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        await As(_ana).StepDownAsync(role, Today, null);
        await As(_bo).StepDownAsync(role, Today, _ana);

        await Roles.EraseForUserAsync(_ana, CancellationToken.None);

        var left = (await _provider.GetRequiredService<IRoleRepository>().GetStepDownsAsync()).Should().ContainSingle().Which;
        left.UserId.Should().Be(_bo);
        left.SuggestedUserId.Should().BeNull();
    }

    [HumansFact]
    public async Task ReassignUserAsync_SurvivorHoldsRole_KeepsTheirPlace()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        await As(_ana).StepDownAsync(role, Today.PlusDays(3), null);

        await Roles.ReassignAsync(_ana, _bo, _rolesAdmin, _clock.GetCurrentInstant(), CancellationToken.None);
        _clock.AdvanceDays(5);
        await RunJobAsync();

        (await HoldersAsync(role)).Should().Equal(_bo);
    }

    private IRoleStepDownService As(Guid userId)
    {
        _caller.AsUser(userId);
        return StepDowns;
    }

    private Task RunJobAsync()
    {
        _caller.AsSystem("roles-daily");
        return StepDowns.RunDailyAsync();
    }

    private async Task<StepDownView> MineAsync(Guid userId) =>
        (await As(userId).GetStepDownsAsync()).Should().ContainSingle().Which;

    private async Task<IReadOnlyList<Guid>> HoldersAsync(Guid roleId) =>
        [.. (await Roles.GetRolesAsync()).Single(r => r.Id == roleId).Holders.Select(h => h.UserId)];

    private Task<Guid> SeedAsync(string name, bool coordinator, int slots, params Guid[] holders) =>
        SeedAsync(name, coordinator, slots, holders, _power);

    private async Task<Guid> SeedAsync(string name, bool coordinator, int slots, Guid[] holders, Guid owner, string kind = "Team")
    {
        var role = new Role
        {
            Id = Guid.NewGuid(),
            OwnerKind = kind,
            OwnerId = owner,
            Name = name,
            Slug = name.ToLowerInvariant().Replace(' ', '-'),
            SlotCount = slots,
            Priorities = [.. Enumerable.Repeat(SlotPriority.None, slots)],
            IsCoordinator = coordinator,
        };
        for (var slot = 0; slot < holders.Length; slot++)
            role.Assignments.Add(new RoleAssignment { Id = Guid.NewGuid(), RoleId = role.Id, UserId = holders[slot], Slot = slot });
        await using var db = new RolesDbContext(_options);
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        return role.Id;
    }
}
