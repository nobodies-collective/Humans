using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Enums;
using Humans.Google.Contracts;
using Humans.Governance.Data;
using Humans.Governance.Domain;
using Humans.Governance.Services;
using Humans.Governance.Tests.Infrastructure;
using Humans.Users.Contracts;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Governance.Tests.Services;

public sealed class GovernanceBodyLinksServiceTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 11, 19, 12, 0);

    private readonly ITeamResourceService _resources = Substitute.For<ITeamResourceService>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IGoogleGroupSync _groupSync = Substitute.For<IGoogleGroupSync>();
    private readonly IGoogleSyncWrite _driveSync = Substitute.For<IGoogleSyncWrite>();
    private readonly TestGovernanceCaller _caller = new(Substitute.For<IUserService>(), Substitute.For<ISystemRoleService>());
    private readonly GovernanceBodyLinksService _sut;

    public GovernanceBodyLinksServiceTests()
    {
        var factory = new TestDbContextFactory<GovernanceDbContext>(
            TestDbOptions.InMemory<GovernanceDbContext>());
        var repository = new GovernanceBodyRepository(factory);
        _sut = new GovernanceBodyLinksService(repository, _resources, _caller.Caller, _audit,
            new GovernanceBodySync(repository, _groupSync, _driveSync), _groupSync, new FakeClock(Now));
        _caller.AsBoard();
    }

    [HumansFact]
    public async Task SetGroupAsync_AddressClaimedElsewhere_SavesWithWarning()
    {
        _groupSync.IsClaimedAsync("saferspace@nobodies.team", Arg.Any<CancellationToken>()).Returns(true);

        var result = await _sut.SetGroupAsync(GovernanceBody.Board, "saferspace");

        result.Success.Should().BeTrue();
        result.InUseElsewhere.Should().BeTrue();
    }

    [HumansFact]
    public async Task SetGroup_AcceptsFullAddress_RefusesBadOrTakenName()
    {
        (await _sut.SetGroupAsync(GovernanceBody.Colaboradores, " Colaboradores@nobodies.team ")).Success.Should().BeTrue();
        (await _sut.SetGroupAsync(GovernanceBody.Board, "colaboradores")).ErrorKey
            .Should().Be(GovernanceBodyLinksService.GroupNameTaken);
        (await _sut.SetGroupAsync(GovernanceBody.Board, "board@gmail.com")).ErrorKey
            .Should().Be(GovernanceBodyLinksService.InvalidGroupName);

        (await _sut.GetAllAsync()).Single(b => b.Body == GovernanceBody.Colaboradores).GoogleGroupPrefix.Should().Be("colaboradores");
        await _groupSync.Received(1).RequestSyncAsync("colaboradores@nobodies.team", Arg.Any<CancellationToken>(), GoogleSyncSource.SystemTeamSync);
        await _audit.Received(1).LogAsync(GovernanceAuditActions.GovernanceBodyLinksChanged, Arg.Any<string>(), GovernanceBodyLinksService.AuditIds[GovernanceBody.Colaboradores],
            "Colaboradores group set to colaboradores@nobodies.team", Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task AddFile_GoogleFindsIt_AddedThenRemoved()
    {
        _resources.LookUpDriveLinkAsync("https://drive/ok", Arg.Any<CancellationToken>()).Returns(new DriveLinkLookup(
            new DriveLinkItem("folder-1", GoogleResourceType.DriveFolder, "Shared/Board", "https://drive/folder-1")));
        _resources.LookUpDriveLinkAsync("https://drive/no", Arg.Any<CancellationToken>()).Returns(new DriveLinkLookup(null, "Not found."));

        (await _sut.AddFileAsync(GovernanceBody.Board, "https://drive/no", DrivePermissionLevel.Viewer)).GoogleMessage
            .Should().Be("Not found.");
        (await _sut.AddFileAsync(GovernanceBody.Board, "https://drive/ok", DrivePermissionLevel.Viewer)).Success
            .Should().BeTrue();
        (await _sut.AddFileAsync(GovernanceBody.Board, "https://drive/ok", DrivePermissionLevel.Viewer)).ErrorKey
            .Should().Be(GovernanceBodyLinksService.FileAlreadyLinked);

        var file = (await _sut.GetAllAsync()).Single(b => b.Body == GovernanceBody.Board).Files.Single();
        (file.GoogleId, file.Name, file.PermissionLevel).Should().Be(("folder-1", "Shared/Board", DrivePermissionLevel.Viewer));
        await _driveSync.Received(1).RequestSyncAsync("folder-1", Arg.Any<CancellationToken>());

        (await _sut.RemoveFileAsync(GovernanceBody.Board, file.Id)).Success.Should().BeTrue();
        (await _sut.GetAllAsync()).Single(b => b.Body == GovernanceBody.Board).Files.Should().BeEmpty();
        await _audit.Received(2).LogAsync(GovernanceAuditActions.GovernanceBodyLinksChanged, Arg.Any<string>(), GovernanceBodyLinksService.AuditIds[GovernanceBody.Board],
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Edits_keep_the_files_a_body_already_has()
    {
        _resources.LookUpDriveLinkAsync("https://drive/kept", Arg.Any<CancellationToken>()).Returns(new DriveLinkLookup(
            new DriveLinkItem("kept", GoogleResourceType.DriveFolder, "Kept", null)));
        _resources.LookUpDriveLinkAsync("https://drive/new", Arg.Any<CancellationToken>()).Returns(new DriveLinkLookup(
            new DriveLinkItem("new", GoogleResourceType.DriveFile, "New", null)));
        await _sut.AddFileAsync(GovernanceBody.Board, "https://drive/kept", DrivePermissionLevel.Viewer);

        (await _sut.AddFileAsync(GovernanceBody.Board, "https://drive/new", DrivePermissionLevel.Viewer)).Success.Should().BeTrue();
        (await _sut.SetGroupAsync(GovernanceBody.Board, "board-2")).Success.Should().BeTrue();

        var board = (await _sut.GetAllAsync()).Single(b => b.Body == GovernanceBody.Board);
        board.GoogleGroupPrefix.Should().Be("board-2");
        board.Files.Select(f => f.GoogleId).Should().BeEquivalentTo(["kept", "new"]);
    }

    [HumansFact]
    public async Task LinkWrites_CallerIsNotBoardOrAdmin_AreDenied()
    {
        Func<Task>[] writes =
        [
            () => _sut.SetGroupAsync(GovernanceBody.Asociados, "taken-over"),
            () => _sut.AddFileAsync(GovernanceBody.Asociados, "https://drive/x", DrivePermissionLevel.Manager),
            () => _sut.RemoveFileAsync(GovernanceBody.Asociados, Guid.NewGuid()),
        ];
        Action[] callers =
        [
            () => _caller.AsMember(),
            () => _caller.AsUsersAdmin(),
            () => _caller.Context.AsSystem("job"),
            () => _caller.Context.AsNobody(),
        ];

        foreach (var signIn in callers)
        {
            signIn();
            foreach (var write in writes) await write.Should().ThrowAsync<AccessDeniedException>();
        }

        (await _sut.GetAllAsync()).Should().OnlyContain(b => b.GoogleGroupPrefix == null && b.Files.Count == 0);
        _audit.ReceivedCalls().Should().BeEmpty();
    }
}
