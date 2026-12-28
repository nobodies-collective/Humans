using AwesomeAssertions;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Interfaces;
using Humans.Google.Contracts;
using Humans.Google.Services;
using Humans.Google.Services.Workspace;
using Humans.Users.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Humans.Google.Tests;

public sealed class DriveInventoryServiceTests
{
    private readonly IDriveInventoryClient _drive = Substitute.For<IDriveInventoryClient>();
    private readonly ITeamResourceGoogleClient _account = Substitute.For<ITeamResourceGoogleClient>();
    private readonly IGoogleDriveAccessSource _source = Substitute.For<IGoogleDriveAccessSource>();
    private readonly IUserEmailService _emails = Substitute.For<IUserEmailService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly IWorkspaceIdentityManagement _identities = Substitute.For<IWorkspaceIdentityManagement>();
    private readonly ICronRunNow _cron = Substitute.For<ICronRunNow>();
    private readonly Queue<Func<DriveInventoryService, CancellationToken, Task>> _callbacks = new();
    private readonly DriveInventoryRun _run;
    private readonly FakeClock _clock = new(Instant.FromUtc(2026, 12, 1, 0, 0));
    private readonly FakeCurrentUserContext _caller = new FakeCurrentUserContext().AsUser(Guid.NewGuid());

    public DriveInventoryServiceTests()
    {
        _run = new DriveInventoryRun(_clock, NullLogger<DriveInventoryRun>.Instance);
        _cron.Run(DriveInventoryService.JobId, Arg.Do<Func<DriveInventoryService, CancellationToken, Task>>(_callbacks.Enqueue));
        _drive.IsConfigured.Returns(true);
        _account.GetServiceAccountEmailAsync().Returns("ours@project.iam.gserviceaccount.com");
        _drive.ListDrivesAsync(default).Returns([new("root", "Departments", false, false)]);
        _drive.ListItemsAsync("root", default).Returns([]);
        _source.GetExpectedAccessAsync().Returns(new Dictionary<string, GoogleDriveAccessClaim>(StringComparer.Ordinal));
        _drive.ListPermissionsAsync(Arg.Any<string>(), default).Returns(new DrivePermissionListResult([], null));
        _emails.MatchByEmailsAsync(Arg.Any<IReadOnlyCollection<string>>()).Returns([]);
        _identities.GetDriveEmailsAsync().Returns(new Dictionary<Guid, DriveEmailOverride>());
    }

    private DriveInventoryService Service(ISystemRoleService? roles = null) => new(_drive, _account,
        Options.Create(new GoogleWorkspaceOptions { Domain = "org.example" }), [_source], _users, _identities,
        _emails, TestGoogleCaller.Create(_caller, roles), _cron, _run, _clock, NullLogger<DriveInventoryService>.Instance);

    private void Grant(string id, params DrivePermission[] permissions) =>
        _drive.ListPermissionsAsync(id, default).Returns(new DrivePermissionListResult(permissions, null));

    private Task RunNextAsync() => _callbacks.Dequeue()(Service(), default);

    private async Task<DriveInventory> ScanAsync()
    {
        var service = Service();
        await service.StartAsync();
        await RunNextAsync();
        return (await service.GetReportAsync()).Inventory!;
    }

    [HumansFact]
    public async Task ScanAsync_UnlinkedNestedFiles_BuildsTreeById()
    {
        _drive.ListItemsAsync("root", default).Returns([
            new("a", "Plan", "folder", false, true),
            new("A", "Plan", "folder", false, true),
            new("folder", "Production", "root", true, false),
            new("private", "Unshared", "root", true, false),
        ]);
        Grant("root", new DrivePermission("1", "user", "reader", "outside@example.com", false));
        Grant("a", new DrivePermission("2", "anyone", "reader", null, false));
        Grant("A", new DrivePermission("3", "domain", "writer", null, false) { Domain = "partner.org", Discoverable = true });

        var result = await ScanAsync();

        result.ItemsChecked.Should().Be(5);
        result.Items.Count(i => i.Shares.Count > 0).Should().Be(3);
        result.Items.First().Shares.Single().Recipient.Should().Be("outside@example.com");
        result.Items.Single(n => n.Item.Id is "folder").Item.Name.Should().Be("Production");
        result.Items.Where(n => n.Item.ParentId is "folder").Select(n => n.Item.Id).Should().BeEquivalentTo(["a", "A"]);
        result.Items.Single(n => n.Item.Id is "A").Shares.Single().Recipient.Should().Be("partner.org");
        result.Items.Select(n => n.Item.Id).Should().NotContain("private");
        await _drive.DidNotReceive().ListPermissionsAsync("private", default);
    }

    [HumansFact]
    public async Task ScanAsync_MixedGrants_SeparatesInternalFromExternalDirectAccess()
    {
        Grant("root",
            new("1", "user", "reader", "someone@ORG.EXAMPLE", false),
            new("2", "domain", "writer", null, false) { Domain = "org.example" },
            new("3", "user", "reader", "ours@project.iam.gserviceaccount.com", false),
            new("4", "user", "reader", "inherited@test.org", true),
            new("5", "user", "reader", "expired@test.org", false) { ExpiresAt = _clock.GetCurrentInstant() },
            new("6", "user", "writer", "deleted@test.org", false) { Deleted = true },
            new("7", "user", "writer", "external@notorg.example", true) { HasDirectComponent = true, DirectRole = "reader" },
            new("8", "group", "reader", "list@org.example", false),
            new("9", "group", "reader", "list@other.example", false),
            new("10", "anyone", "reader", null, false) { Discoverable = true },
            new("11", "user", "reader", null, false));

        var result = await ScanAsync();

        var shares = result.Items.Single().Shares;
        shares.Select(s => s.Audience).Should().BeEquivalentTo([ShareAudience.ExternalUser, ShareAudience.InternalGroup,
            ShareAudience.ExternalGroup, ShareAudience.Public, ShareAudience.Unknown, ShareAudience.InternalUser, ShareAudience.InternalDomain]);
        shares.Count(s => s.Category is "Internal" && s.Priority == SharePriority.Lower).Should().Be(2);
        shares.Count(s => s.Category is "Unverified" && s.Priority == SharePriority.Review).Should().Be(2);
        shares.Single(s => s.Priority == SharePriority.High).Audience.Should().Be(ShareAudience.Public);
        shares.Single(s => s.Recipient is "external@notorg.example").Access.Should().Be("reader");
    }

    [HumansFact]
    public async Task ScanAsync_TeamMember_OnlyClaimedRoleIsExpected()
    {
        var id = Guid.NewGuid();
        var user = UserInfoFixtures.FromUser(new User { Id = id, Email = "person@example.org" });
        _users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>())
            .Returns(new ValueTask<IReadOnlyDictionary<Guid, UserInfo>>(new Dictionary<Guid, UserInfo> { [id] = user }));
        _identities.GetWorkspaceIdentitiesAsync(Arg.Any<IReadOnlyCollection<Guid>>())
            .Returns(new Dictionary<Guid, WorkspaceIdentity> { [id] = new("per.son+tag@gmail.com", GoogleEmailStatus.Valid) });
        _emails.MatchByEmailsAsync(Arg.Any<IReadOnlyCollection<string>>())
            .Returns([new UserEmailMatch("person@gmail.com", id, true, true, _clock.GetCurrentInstant())]);
        _source.GetExpectedAccessAsync().Returns(new Dictionary<string, GoogleDriveAccessClaim>(StringComparer.Ordinal)
        {
            ["root"] = new(new() { [id] = DrivePermissionLevel.Viewer }, [new("Comms", "comms")]),
            ["elevated"] = new(new() { [id] = DrivePermissionLevel.Viewer }),
        });
        _drive.ListItemsAsync("root", default).Returns([
            new("child", "Release", "root", false, true), new("elevated", "Budget", "root", false, true)]);
        var grant = new DrivePermission("1", "user", "reader", "person@gmail.com", false);
        Grant("root", grant);
        Grant("child", grant);
        Grant("elevated", grant with { Role = "writer" });

        var items = (await ScanAsync()).Items;
        var root = items.First();

        root.Teams.Should().Be("Comms");
        root.Shares.Single().Audience.Should().Be(ShareAudience.Expected);
        items.Skip(1).SelectMany(n => n.Shares).Select(s => s.Audience).Should().Equal(ShareAudience.Member, ShareAudience.Member);
        root.Shares.Single().Category.Should().Be("External");
        root.Shares.Single().Priority.Should().Be(SharePriority.Lower);
        items.Single(n => n.Item.Id is "elevated").Shares.Single().Priority.Should().Be(SharePriority.High);
        items.Single(n => n.Item.Id is "child").Shares.Single().Priority.Should().Be(SharePriority.Review);
    }

    [HumansFact]
    public async Task ScanAsync_IncompleteDrive_ReportsGapsBesideResults()
    {
        _drive.ListDrivesAsync(default).Returns([new("root", "Departments", false, false), new("blocked", "Board", false, true)]);
        _drive.ListItemsAsync("blocked", default).ThrowsAsync(new IOException());
        _drive.ListItemsAsync("root", default).Returns([new("1", "Locked", "root", true, true, false)]);
        _drive.ListPermissionsAsync("1", default).Returns(new DrivePermissionListResult(null, new GoogleClientError(403, "denied")));
        Grant("root", new DrivePermission("link", "anyone", "reader", null, false));

        var result = await ScanAsync();

        result.Gaps.Should().Contain(m => m.Contains("Board")).And.Contain(m => m.Contains("access denied"))
            .And.Contain(m => m.Contains("folder contents unavailable"));
        result.Items.First().Shares.Single().Audience.Should().Be(ShareAudience.Link);
        result.Items.Select(n => n.Item.Name).Should().Equal("Departments", "Board");
        result.Items.Select(n => n.GapCount).Should().Equal(2, 1);
    }

    [HumansFact]
    public async Task ScanAsync_ListingFailed_OmitsUnverifiedMissingItems()
    {
        _source.GetExpectedAccessAsync().Returns(new Dictionary<string, GoogleDriveAccessClaim>(StringComparer.Ordinal)
        {
            ["private"] = new([], ResourceName: "Team minutes"),
            ["reports"] = new([], [new("Finance", "finance")]),
        });
        _drive.ListItemsAsync("root", default).ThrowsAsync(new IOException());

        var inventory = await ScanAsync();

        inventory.Gaps.Should().ContainSingle().Which.Should().Contain("Departments").And.Contain("listing failed");
    }

    [HumansFact]
    public async Task ScanAsync_MissingTeamItems_NamesLinkedTeams()
    {
        _source.GetExpectedAccessAsync().Returns(new Dictionary<string, GoogleDriveAccessClaim>(StringComparer.Ordinal)
        {
            ["one"] = new([], [new("Comms", "comms"), new("Art", "art")]),
            ["two"] = new([], [new("Finance", "finance")]),
            ["three"] = new([], [new("Board", "board")], ResourceName: "Board minutes"),
        });

        var inventory = await ScanAsync();

        inventory.Gaps.Should().HaveCount(3).And.Contain(g => g.Contains("Comms, Art"))
            .And.Contain(g => g.Contains("Finance")).And.Contain(g => g.Contains("Board minutes"));
    }

    [HumansFact]
    public async Task StartAsync_ConcurrentRequests_SharesOneRun()
    {
        var service = Service();
        await service.StartAsync();
        await Service().StartAsync();
        _cron.Received(1).Run(DriveInventoryService.JobId, Arg.Any<Func<DriveInventoryService, CancellationToken, Task>>());
        (await service.GetReportAsync()).Running.Should().BeTrue();
        await RunNextAsync();
        var cached = await Service().GetReportAsync();
        cached.Inventory!.Items.Should().ContainSingle().Which.Shares.Should().BeEmpty();
        cached.Running.Should().BeFalse();
        (await Service().GetReportAsync()).Should().BeSameAs(cached);
        await _drive.Received(1).ListDrivesAsync(default);
    }

    [HumansFact]
    public async Task StartAsync_ExpiredCallback_PreservesReportedTimeout()
    {
        var previous = await ScanAsync();
        var service = Service();
        await service.StartAsync();
        _clock.Advance(Duration.FromMinutes(2));
        var expired = await service.GetReportAsync();
        expired.Error.Should().Contain("did not start");

        _clock.Advance(Duration.FromSeconds(1));
        await RunNextAsync();

        var result = await service.GetReportAsync();
        result.Error.Should().Be(expired.Error);
        result.Finished.Should().Be(expired.Finished);
        result.Inventory.Should().BeSameAs(previous);
        await _drive.Received(1).ListDrivesAsync(default);
    }

    [HumansFact]
    public async Task StartAsync_LateCallbackWithoutPolling_RejectsExpiredRequest()
    {
        var service = Service();
        await service.StartAsync();
        _clock.Advance(Duration.FromSeconds(61));
        await RunNextAsync();

        (await service.GetReportAsync()).Error.Should().Contain("did not start");
        await _drive.DidNotReceive().ListDrivesAsync(default);
    }

    [HumansFact]
    public async Task StartAsync_DelayedCallback_CannotClaimRetry()
    {
        var service = Service();
        await service.StartAsync();
        _clock.Advance(Duration.FromMinutes(2));
        (await service.GetReportAsync()).Error.Should().Contain("did not start");
        await service.StartAsync();
        var retry = await service.GetReportAsync();
        await RunNextAsync();
        (await service.GetReportAsync()).Should().BeSameAs(retry);
        await _drive.DidNotReceive().ListDrivesAsync(default);
        await RunNextAsync();
        (await service.GetReportAsync()).Inventory.Should().NotBeNull();
    }

    [HumansFact]
    public async Task ScanAsync_FailedRefresh_KeepsDatedSnapshotWithError()
    {
        var previous = await ScanAsync();
        _drive.ListDrivesAsync(default).ThrowsAsync(new IOException("Offline"));
        var service = Service();
        await service.StartAsync();
        await Xunit.Assert.ThrowsAsync<IOException>(RunNextAsync);
        var failed = await service.GetReportAsync();
        failed.Error.Should().Contain("failed");
        failed.Inventory.Should().BeSameAs(previous);
        failed.Running.Should().BeFalse();
    }

    [HumansFact]
    public async Task ScanAsync_Refresh_ReplacesSnapshotOnlyOnCompletion()
    {
        var previous = await ScanAsync();
        _clock.Advance(Duration.FromMinutes(10));
        var service = Service();
        await service.StartAsync();
        (await Service().GetReportAsync()).Inventory.Should().BeSameAs(previous);
        _drive.ListItemsAsync("root", default).Returns(_ =>
        {
            var progress = _run.Read();
            progress.Running.Should().BeTrue();
            progress.Progress.Should().Contain("1 of 1");
            progress.Inventory.Should().BeSameAs(previous);
            return Task.FromResult<IReadOnlyList<InventoryItem>>([new("file", "Brief", "absent", false, true)]);
        });
        Grant("file", new DrivePermission("link", "anyone", "reader", null, false));
        await RunNextAsync();

        var current = (await service.GetReportAsync()).Inventory!;
        current.ScannedAt.Should().Be(_clock.GetCurrentInstant());
        current.Items.Last().Item.ParentId.Should().Be("root");
        current.Items.Last().Shares.Single().Priority.Should().Be(SharePriority.High);
        current.Gaps.Should().ContainSingle().Which.Should().Contain("parent path unavailable");
        previous.Items.Should().ContainSingle();
    }

    [HumansFact]
    public async Task ScanAsync_MissingDrives_KeepsPriorResultsWithWarning()
    {
        var previous = await ScanAsync();
        _drive.ListDrivesAsync(default).Returns([]);
        await Service().StartAsync();
        await RunNextAsync();
        var report = await Service().GetReportAsync();
        report.Inventory.Should().BeSameAs(previous);
        report.Error.Should().Contain("No shared drives visible");
    }

    [HumansFact]
    public async Task StartAsync_Unconfigured_ShowsUnavailable()
    {
        _drive.IsConfigured.Returns(false);
        var service = Service();
        await service.StartAsync();
        (await service.GetReportAsync()).Error.Should().Contain("service account");
        _cron.DidNotReceiveWithAnyArgs().Run<DriveInventoryService>(default!, default!);
    }

    [HumansFact]
    public async Task GetReportAsync_NonAdmin_DeniesBothOperations()
    {
        await ScanAsync();
        var service = Service(Substitute.For<ISystemRoleService>());
        var read = await Xunit.Assert.ThrowsAsync<AccessDeniedException>(service.GetReportAsync);
        var scan = await Xunit.Assert.ThrowsAsync<AccessDeniedException>(service.StartAsync);
        read.Message.Should().Be("Only an Admin does this.");
        scan.Message.Should().Be(read.Message);
    }
}
