using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Configuration;
using Humans.Base.Constants;
using Humans.Base.Interfaces;
using Humans.Email.Contracts;
using Humans.Google.Contracts;
using Humans.Notifications.Contracts;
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
    private const string Written = "The generator order";

    private readonly Guid _power = Guid.NewGuid();
    private readonly Guid _lights = Guid.NewGuid();
    private readonly Guid _camp = Guid.NewGuid();
    private readonly Guid _ana = Guid.NewGuid();
    private readonly Guid _bo = Guid.NewGuid();
    private readonly Guid _lead = Guid.NewGuid();
    private readonly Guid _rolesAdmin = Guid.NewGuid();
    private readonly Guid _board = Guid.NewGuid();
    private readonly Guid _stranger = Guid.NewGuid();
    private readonly FakeCurrentUserContext _caller = new();
    private readonly FakeClock _clock = new(Instant.FromUtc(2027, 1, 4, 12, 0));
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly INotificationEmitter _notifications = Substitute.For<INotificationEmitter>();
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
        campOwner.EnsureMemberAsync(default, default, default).ReturnsForAnyArgs((string?)null);
        campOwner.ListAsync(Arg.Any<CancellationToken>()).Returns([new RoleOwnerInfo(_camp, "stars", "Stars", false, "/Barrios/stars")]);
        var systemRoles = Substitute.For<ISystemRoleService>();
        systemRoles.GetActiveForUserAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call =>
            call.Arg<Guid>() == _rolesAdmin ? [new SystemRoleSnapshot(RolesSystemRoles.RolesAdmin, null)]
            : call.Arg<Guid>() == _board ? [new SystemRoleSnapshot(RoleNames.Board, null)] : []);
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
        services.AddSingleton(_notifications);
        services.AddSingleton(Substitute.For<IGoogleGroupSync>());
        services.AddSingleton(Substitute.For<IStringLocalizerFactory>());
        services.AddSingleton<IClock>(_clock);
        services.AddSingleton<ICurrentUserContext>(_caller);
        services.AddSingleton(Options.Create(new EmailSettings()));
        services.AddSingleton<RolesEmails>();
        services.AddScoped<IRoleStepDownService, RoleStepDownService>();
        services.AddScoped<IRoleTextService, RoleTextService>();
        services.AddKeyedScoped<IRoleManagementService, RoleService>(CachingRoleService.InnerServiceKey);
        services.AddSingleton<CachingRoleService>();
        services.AddSingleton<IRoleManagementService>(sp => sp.GetRequiredService<CachingRoleService>());
        _provider = services.BuildServiceProvider();
    }

    public void Dispose() => _provider.Dispose();

    private IRoleStepDownService StepDowns => _provider.GetRequiredService<IRoleStepDownService>();

    private IRoleTextService Texts => _provider.GetRequiredService<IRoleTextService>();

    private CachingRoleService Roles => _provider.GetRequiredService<CachingRoleService>();

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StepDownAsync_Today_FreesOnlyThatRole(bool coordinator)
    {
        var role = await SeedAsync("Contact point", coordinator, 1, _ana);
        var other = await SeedAsync("Reporter", false, 1, _ana);

        (await As(_ana).StepDownAsync(role, Today, null, null)).Should().BeNull();

        (await HoldersAsync(role)).Should().BeEmpty();
        (await HoldersAsync(other)).Should().Equal(_ana);
    }

    [HumansFact]
    public async Task StepDownAsync_LaterDay_SavesRunBookWithLastDay()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        (await As(_ana).StepDownAsync(role, Today.PlusDays(14), null, Written)).Should().BeNull();

        var texts = await Texts.GetAsync(role);
        texts.RunBook.Should().Be(Written);
        texts.LastDays.Should().ContainSingle().Which.Should().Be(new KeyValuePair<Guid, LocalDate>(_ana, Today.PlusDays(14)));
    }

    [HumansFact]
    public async Task StepDownAsync_NotHolder_IsRefused()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        (await As(_lead).StepDownAsync(role, Today, null, Written)).Should().Be("Roles_Refusal_NotYours");

        (await HoldersAsync(role)).Should().Equal(_ana);
        (await TextsAs(_ana).GetAsync(role)).RunBook.Should().BeNull();
    }

    [HumansFact]
    public async Task CampRole_HasNoStepDownRunBookOrEmail()
    {
        var role = await SeedAsync("Camp Lead", true, 2, [_ana], _camp, "Camp");

        (await As(_ana).StepDownAsync(role, Today, null, Written)).Should().Be("Roles_Refusal_TeamRolesOnly");
        (await TextsAs(_ana).SaveAsync(role, RoleText.RunBook, Written)).Should().Be("Roles_Refusal_NoRole");
        _caller.AsUser(_rolesAdmin);
        (await Roles.AssignAsync(role, _bo)).Refusal.Should().BeNull();

        (await HoldersAsync(role)).Should().Equal(_ana, _bo);
        _sent.Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData(-1)]
    [InlineData(60)]
    public async Task StepDownAsync_DateOutOfRange_IsRefused(int days)
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        (await As(_ana).StepDownAsync(role, Today.PlusDays(days), null, null)).Should().Be("Roles_Refusal_StopDate");
    }

    [HumansFact]
    public async Task StepDownAsync_Twice_IsRefused()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null, null);

        (await As(_ana).StepDownAsync(role, Today, null, null)).Should().Be("Roles_Refusal_AlreadySteppingDown");
    }

    [HumansFact]
    public async Task RunDailyAsync_DayAfterLastDay_FreesTheRole()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(role, Today.PlusDays(3), null, null);

        _clock.AdvanceDays(3);
        await RunJobAsync();
        (await HoldersAsync(role)).Should().Equal(_ana);
        _clock.AdvanceDays(1);
        await RunJobAsync();

        (await HoldersAsync(role)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task KeepRoleAsync_BeforeLastDay_JobLeavesTheRole()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(role, Today.PlusDays(3), null, null);

        (await As(_stranger).KeepRoleAsync(role)).Should().Be("Roles_Refusal_NotYours");
        (await As(_ana).KeepRoleAsync(role)).Should().BeNull();
        _clock.AdvanceDays(5);
        await RunJobAsync();

        (await HoldersAsync(role)).Should().Equal(_ana);
    }

    [HumansFact]
    public async Task StepDownAsync_CoordinatorRole_TellsEveryoneConcerned()
    {
        var role = await SeedAsync("Coordinator", true, 2, _ana, _lead);

        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null, null);

        _sent.Select(m => m.UserId).Should().BeEquivalentTo([_rolesAdmin, _lead]);
    }

    [HumansFact]
    public async Task StepDownAsync_SubTeamWithoutCoordinator_TellsParentsCoordinator()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Lamp keeper", false, 1, [_ana], _lights);

        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null, null);

        _sent.Should().ContainSingle().Which.UserId.Should().Be(_lead);
    }

    [HumansFact]
    public async Task StepDownAsync_OnlyCoordinatorIsLeaving_TellsRolesAdmin()
    {
        await SeedAsync("Coordinator", true, 1, _ana);
        var role = await SeedAsync("Contact point", false, 1, _ana);

        await As(_ana).StepDownAsync(role, Today.PlusDays(14), null, null);

        _sent.Should().ContainSingle().Which.UserId.Should().Be(_rolesAdmin);
    }

    [HumansFact]
    public async Task StepDownAsync_Suggestion_IsOnlyInTheEmail()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Contact point", false, 1, _ana);

        await As(_ana).StepDownAsync(role, Today.PlusDays(14), _stranger, null);

        var sent = _sent.Should().ContainSingle().Which;
        sent.UserId.Should().Be(_lead);
        sent.HtmlBody.Should().Contain("Roles_Email_SteppingDown_Suggested");
    }

    [HumansFact]
    public async Task AssignAsync_RoleOthersHold_EmailsOnlyTheNewPerson()
    {
        var role = await SeedAsync("Contact point", false, 3, _ana, _stranger);
        await SeedAsync("Coordinator", true, 1, _lead);

        _caller.AsUser(_lead);
        await Roles.AssignAsync(role, _bo);

        var sent = _sent.Should().ContainSingle().Which;
        sent.UserId.Should().Be(_bo);
        sent.TemplateName.Should().Be("role_new");
    }

    [HumansFact]
    public async Task LeaveAsync_SeveralRoles_TellsForEach()
    {
        var pending = await SeedAsync("Coordinator", true, 1, _ana);
        var role = await SeedAsync("Contact point", false, 1, _ana);
        await As(_ana).StepDownAsync(pending, Today.PlusDays(14), null, null);
        _sent.Clear();

        _caller.AsUser(_ana);
        await Roles.LeaveAsync(new Owner("Team", _power));

        (await HoldersAsync(pending)).Should().BeEmpty();
        (await HoldersAsync(role)).Should().BeEmpty();
        _sent.Should().HaveCount(2).And.OnlyContain(m => m.UserId == _rolesAdmin && m.TemplateName == "role_stepping_down");
    }

    [HumansFact]
    public async Task RemoveAsync_ByOthers_TellsNobody()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        _caller.AsUser(_lead);
        await Roles.RemoveAsync(new Owner("Team", _power), _ana);

        (await HoldersAsync(role)).Should().BeEmpty();
        _sent.Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunBook_OtherMember_IsRefused(bool isPublic)
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Contact point", false, 2, [_ana, _bo], _power, isPublic: isPublic);
        (await TextsAs(_ana).SaveAsync(role, RoleText.RunBook, Written)).Should().BeNull();

        foreach (var reader in new[] { _ana, _bo, _lead, _rolesAdmin, _board })
            (await TextsAs(reader).GetAsync(role)).RunBook.Should().Be(Written);
        (await TextsAs(_stranger).GetAsync(role)).Should().Be(RoleTextsView.Nothing);
        (await TextsAs(_stranger).GetHistoryAsync(role, RoleText.RunBook)).Should().BeNull();

        (await TextsAs(_lead).SaveAsync(role, RoleText.RunBook, "Changed")).Should().BeNull();
        (await TextsAs(_board).SaveAsync(role, RoleText.RunBook, "No")).Should().Be("Roles_Refusal_NotAllowed");
        (await TextsAs(_stranger).SaveAsync(role, RoleText.RunBook, "No")).Should().Be("Roles_Refusal_NotAllowed");
        (await TextsAs(_ana).GetAsync(role)).RunBook.Should().Be("Changed");
    }

    [HumansFact]
    public async Task GetVisibleRolesAsync_PrivateRole_IsSeenByItsHolders()
    {
        var role = await SeedAsync("Listening post", false, 2, [_ana], _power, isPublic: false);

        (await Roles.GetVisibleRolesAsync(_ana)).Should().ContainSingle().Which.Id.Should().Be(role);
        (await Roles.GetVisibleRolesAsync(_stranger)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task SaveAsync_RunBook_IsAuditedWithoutItsText()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        await TextsAs(_ana).SaveAsync(role, RoleText.RunBook, Written);
        await TextsAs(_ana).SaveAsync(role, RoleText.RunBook, $" {Written}\r\n");

        var entry = _audit.ReceivedCalls().Should().ContainSingle().Which.GetArguments();
        entry[0].Should().Be(RolesAuditActions.RunBookChanged);
        entry.OfType<string>().Should().NotContain(text => text.Contains(Written, StringComparison.Ordinal));
    }

    [HumansFact]
    public async Task SaveAsync_UntouchedOutline_WritesNothing()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        var outline = RoleTexts.RunBookOutline(_provider.GetRequiredService<IStringLocalizer<RolesResource>>());

        (await TextsAs(_ana).SaveAsync(role, RoleText.RunBook, outline.ReplaceLineEndings("\r\n"))).Should().BeNull();

        (await Texts.GetAsync(role)).RunBook.Should().BeNull();
        (await Texts.GetHistoryAsync(role, RoleText.RunBook)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task SaveAsync_TextTooLong_IsRefused()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);

        (await TextsAs(_ana).SaveAsync(role, RoleText.Description, new string('a', Role.DescriptionMaxLength + 1)))
            .Should().Be("Roles_Refusal_TextTooLong");
    }

    [HumansFact]
    public async Task RestoreAsync_EarlierVersion_BecomesTheNewest()
    {
        var role = await SeedAsync("Contact point", false, 1, _ana);
        foreach (var text in new[] { "First", "Second" })
        {
            await TextsAs(_ana).SaveAsync(role, RoleText.RunBook, text);
            _clock.AdvanceDays(1);
        }
        var first = (await Texts.GetHistoryAsync(role, RoleText.RunBook))!.Single(v => string.Equals(v.Text, "First", StringComparison.Ordinal));

        (await Texts.RestoreAsync(role, first.Id)).Should().BeNull();

        (await Texts.GetAsync(role)).RunBook.Should().Be("First");
        (await Texts.GetHistoryAsync(role, RoleText.RunBook))!.Select(v => v.Text).Should().Equal("First", "Second", "First");
        (await TextsAs(_stranger).RestoreAsync(role, first.Id)).Should().Be("Roles_Refusal_NotAllowed");
    }

    [HumansFact]
    public async Task SaveAsync_DescriptionByHolder_NotifiesCoordinators()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Contact point", false, 1, [_ana], _power, description: "Old");
        await Roles.GetRolesAsync();

        (await TextsAs(_ana).SaveAsync(role, RoleText.Description, "New")).Should().BeNull();

        (await Roles.GetRolesAsync()).Single(r => r.Id == role).Description.Should().Be("New");
        var versions = await Texts.GetHistoryAsync(role, RoleText.Description);
        versions!.Select(v => (v.Text, v.SavedByUserId)).Should().Equal(("New", _ana), ("Old", null));
        NotifiedUserIds().Should().Equal(_lead);
        _sent.Should().BeEmpty();
    }

    [HumansFact]
    public async Task SaveAsync_OnlyCoordinatorsOwnDescription_NotifiesTheParentsCoordinator()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Lights coordinator", true, 1, [_ana], _lights);

        await TextsAs(_ana).SaveAsync(role, RoleText.Description, "New");

        NotifiedUserIds().Should().Equal(_lead);
        (await TextsAs(_lead).GetHistoryAsync(role, RoleText.Description)).Should().ContainSingle("the notification links there");
    }

    [HumansFact]
    public async Task SaveAsync_DescriptionByItsCoordinator_NotifiesNobody()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        var role = await SeedAsync("Contact point", false, 1, _ana);

        await TextsAs(_lead).SaveAsync(role, RoleText.Description, "New");

        NotifiedUserIds().Should().BeEmpty();
    }

    [HumansFact]
    public async Task CreateAsync_Description_StartsItsHistory()
    {
        await SeedAsync("Coordinator", true, 1, _lead);
        _caller.AsUser(_lead);
        var input = new RoleInput("Reporter", null, "Writes", 1, [SlotPriority.None], SortOrder: 0, RolePeriod.Event, null,
            IsPublic: true, IsCoordinator: false, [], null);
        var role = (await Roles.CreateAsync(new Owner("Team", _power), input)).Role!;
        _clock.AdvanceDays(1);

        (await Roles.UpdateAsync(role.Id, input with { Description = "" })).Refusal.Should().BeNull();

        (await Texts.GetHistoryAsync(role.Id, RoleText.Description))!.Select(v => (v.Text, v.SavedByUserId))
            .Should().Equal((null, _lead), ("Writes", _lead));
    }

    [HumansFact]
    public async Task EraseForUserAsync_SavedTexts_StayWithoutTheirName()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        await TextsAs(_ana).SaveAsync(role, RoleText.RunBook, Written);

        await Roles.EraseForUserAsync(_ana, CancellationToken.None);

        (await HoldersAsync(role)).Should().Equal(_bo);
        var version = (await TextsAs(_bo).GetHistoryAsync(role, RoleText.RunBook)).Should().ContainSingle().Which;
        version.Text.Should().Be(Written);
        version.SavedByUserId.Should().BeNull();
    }

    [HumansFact]
    public async Task ContributeForUserAsync_Holder_HasLastDayWithOwnTexts()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        await TextsAs(_bo).SaveAsync(role, RoleText.RunBook, "By Bo");
        await As(_ana).StepDownAsync(role, Today.PlusDays(3), null, Written);

        var slices = await Roles.ContributeForUserAsync(_ana, CancellationToken.None);

        var export = System.Text.Json.JsonSerializer.Serialize(slices.Select(s => s.Data));
        export.Should().Contain("2027-01-07").And.Contain(Written).And.NotContain("By Bo");
    }

    [HumansFact]
    public async Task ReassignUserAsync_SurvivorHoldsRole_KeepsTheirPlace()
    {
        var role = await SeedAsync("Contact point", false, 2, _ana, _bo);
        await As(_ana).StepDownAsync(role, Today.PlusDays(3), null, Written);

        await Roles.ReassignAsync(_ana, _bo, _rolesAdmin, _clock.GetCurrentInstant(), CancellationToken.None);
        _clock.AdvanceDays(5);
        await RunJobAsync();

        (await HoldersAsync(role)).Should().Equal(_bo);
        (await TextsAs(_bo).GetHistoryAsync(role, RoleText.RunBook)).Should().ContainSingle().Which.SavedByUserId.Should().Be(_bo);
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

    private IRoleTextService TextsAs(Guid userId)
    {
        _caller.AsUser(userId);
        return Texts;
    }

    private IEnumerable<Guid> NotifiedUserIds() =>
        _notifications.ReceivedCalls().SelectMany(c => c.GetArguments().OfType<IReadOnlyList<Guid>>()).SelectMany(ids => ids);

    private async Task<IReadOnlyList<Guid>> HoldersAsync(Guid roleId) =>
        [.. (await Roles.GetRolesAsync()).Single(r => r.Id == roleId).Holders.Select(h => h.UserId)];

    private Task<Guid> SeedAsync(string name, bool coordinator, int slots, params Guid[] holders) =>
        SeedAsync(name, coordinator, slots, holders, _power);

    private async Task<Guid> SeedAsync(string name, bool coordinator, int slots, Guid[] holders, Guid owner, string kind = "Team", bool isPublic = true, string? description = null)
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
            IsPublic = isPublic,
            Description = description,
        };
        for (var slot = 0; slot < holders.Length; slot++)
            role.Assignments.Add(new RoleAssignment { Id = Guid.NewGuid(), RoleId = role.Id, UserId = holders[slot], Slot = slot });
        await using var db = new RolesDbContext(_options);
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        return role.Id;
    }
}
