using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Governance.Data;
using Humans.Google.Contracts;
using Humans.Governance.Domain;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Governance.Services;
using Humans.Users.Contracts;
using Humans.Governance.Tests.Infrastructure;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Governance.Tests.Services;

public sealed class GovernanceBoardSeatsTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 11, 19, 12, 0);
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly ISystemRoleWrite _write = Substitute.For<ISystemRoleWrite>();

    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly TestGovernanceCaller _caller;

    public GovernanceBoardSeatsTests()
    {
        _caller = new TestGovernanceCaller(_users, _roles);
        _caller.AsUsersAdmin();
    }

    private readonly GovernanceBodyRepository _repo = new(new TestDbContextFactory<GovernanceDbContext>(
        TestDbOptions.InMemory<GovernanceDbContext>()));

    private readonly IGoogleGroupSync _groupSync = Substitute.For<IGoogleGroupSync>();

    private GovernanceBoardSeats Seats() =>
        new(_roles, _write, _caller.Caller, _users, _repo, _audit,
            new GovernanceBodySync(_repo, _groupSync, Substitute.For<IGoogleSyncWrite>()), new FakeClock(Now));

    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();

    private void OnBoard(params Guid[] userIds)
    {
        _roles.GetActiveUserIdsInRoleAsync(RoleNames.Board, Arg.Any<CancellationToken>()).Returns(userIds);
        _roles.IsUserBoardMemberAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => userIds.Contains(ci.Arg<Guid>()));
    }

    [HumansFact]
    public async Task SetPosition_ExistingHolder_MovesOfficeDropsOldOne()
    {
        var (ana, ben) = (Guid.NewGuid(), Guid.NewGuid());
        OnBoard(ana, ben);
        await Seats().SetPositionAsync(BoardPosition.President, ana);
        await Seats().SetPositionAsync(BoardPosition.Treasurer, ben);

        await Seats().SetPositionAsync(BoardPosition.President, ben);

        (await Seats().GetPositionsAsync()).Should().BeEquivalentTo(
            new Dictionary<Guid, BoardPosition> { [ben] = BoardPosition.President });
        await _audit.Received(1).LogAsync(GovernanceAuditActions.BoardPositionSet, Arg.Any<string>(), ana,
            "Board office President removed", Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<string?>());
        await _audit.Received(1).LogAsync(GovernanceAuditActions.BoardPositionSet, Arg.Any<string>(), ben,
            "Board office President given (gave up Treasurer)", Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task ClearPosition_RemovesOffice_NoOpWithoutOne()
    {
        var ana = Guid.NewGuid();
        OnBoard(ana);
        (await Seats().ClearPositionAsync(ana)).Success.Should().BeTrue();
        await Seats().SetPositionAsync(BoardPosition.Secretary, ana);

        await Seats().ClearPositionAsync(ana);

        (await _repo.GetBoardPositionsAsync()).Should().BeEmpty();
        await _audit.Received(1).LogAsync(GovernanceAuditActions.BoardPositionSet, Arg.Any<string>(), ana,
            "Board office Secretary removed", Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task Office_RequiresCurrentBoardSeat()
    {
        var (ana, outsider) = (Guid.NewGuid(), Guid.NewGuid());
        OnBoard(ana);
        (await Seats().SetPositionAsync(BoardPosition.Secretary, outsider)).ErrorKey
            .Should().Be(GovernanceBoardSeats.NotOnBoard);
        await Seats().SetPositionAsync(BoardPosition.Secretary, ana);
        var seat = Row(ana, RoleNames.Board);
        _roles.GetByUserIdAsync(ana, Arg.Any<CancellationToken>()).Returns([seat]);
        _write.RevokeRoleAsync(seat.Id, Arg.Any<Guid>(), null, Arg.Any<CancellationToken>()).Returns(new SystemRoleResult(true));

        await Seats().EndAsync(ana);

        (await _repo.GetBoardPositionsAsync()).Should().BeEmpty();
    }

    [HumansFact]
    public async Task Merge_moves_the_office_unless_the_survivor_holds_one()
    {
        var (from, to, other) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await _repo.SetBoardPositionAsync(BoardPosition.Secretary, from, Now);
        await Seats().ReassignAsync(from, to, Guid.NewGuid(), Now, CancellationToken.None);
        await _repo.SetBoardPositionAsync(BoardPosition.Treasurer, other, Now);
        await Seats().ReassignAsync(other, to, Guid.NewGuid(), Now, CancellationToken.None);

        (await _repo.GetBoardPositionsAsync()).Select(p => (p.Position, p.UserId))
            .Should().BeEquivalentTo([(BoardPosition.Secretary, to)]);
    }

    [HumansFact]
    public async Task Add_UnavailableRoleTarget_RefusesSeat()
    {
        var userId = Guid.NewGuid();
        _users.GetUserInfoAsync(userId, Arg.Any<CancellationToken>()).Returns(
            UserInfo.Create(new User { Id = userId }, [], [], null) with { State = UserState.Active });
        _write.AssignRoleAsync(userId, RoleNames.Board, Arg.Any<Guid>(), null, Arg.Any<CancellationToken>())
            .Returns(new SystemRoleResult(false, "UserUnavailable"));

        var result = await Seats().AddAsync(userId);

        result.ErrorKey.Should().Be(GovernanceBoardSeats.InactiveAccount);
        _groupSync.ReceivedCalls().Should().BeEmpty();
        _audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task Add_refuses_an_unknown_account()
    {
        (await Seats().AddAsync(Guid.NewGuid())).ErrorKey.Should().Be(GovernanceBoardSeats.InactiveAccount);

        _write.ReceivedCalls().Should().BeEmpty();
    }

    private static SystemRoleSummarySnapshot Row(Guid userId, string role, Instant? validTo = null) =>
        new(Guid.NewGuid(), userId, null, role, Now - Duration.FromDays(30), validTo, null, Guid.NewGuid());

    [HumansFact]
    public async Task End_ends_only_the_active_Board_seat()
    {
        var userId = Guid.NewGuid();
        var board = Row(userId, RoleNames.Board);
        _roles.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns(
            [Row(userId, "TeamsAdmin"), Row(userId, RoleNames.Board, Now - Duration.FromDays(1)), board]);
        _write.RevokeRoleAsync(board.Id, Arg.Any<Guid>(), null, Arg.Any<CancellationToken>()).Returns(new SystemRoleResult(true));

        (await Seats().EndAsync(userId)).Success.Should().BeTrue();

        await _write.Received(1).RevokeRoleAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        await _write.Received(1).RevokeRoleAsync(board.Id, Arg.Any<Guid>(), null, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task End_refuses_someone_without_a_Board_seat()
    {
        var userId = Guid.NewGuid();
        _roles.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([Row(userId, "TeamsAdmin")]);

        (await Seats().EndAsync(userId)).Success.Should().BeFalse();

        await _write.DidNotReceive().RevokeRoleAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task SeatWrites_CallerIsNotSeatManager_AreDenied()
    {
        var target = Guid.NewGuid();
        Func<Task>[] writes =
        [
            () => Seats().AddAsync(target),
            () => Seats().EndAsync(target),
            () => Seats().SetPositionAsync(BoardPosition.Secretary, target),
            () => Seats().ClearPositionAsync(target),
        ];
        Action[] callers =
        [
            () => _caller.AsMember(),
            () => _caller.AsBoard(),
            () => _caller.Context.AsSystem("job"),
            () => _caller.Context.AsNobody(),
        ];

        foreach (var signIn in callers)
        {
            signIn();
            foreach (var write in writes) await write.Should().ThrowAsync<AccessDeniedException>();
        }

        _write.ReceivedCalls().Should().BeEmpty();
        _audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task ClearPosition_CallerIsAdmin_IsAllowed()
    {
        _caller.AsAdmin();

        (await Seats().ClearPositionAsync(Guid.NewGuid())).Success.Should().BeTrue();
    }
}
