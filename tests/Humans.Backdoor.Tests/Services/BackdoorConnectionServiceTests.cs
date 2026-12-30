using System.Collections.Immutable;
using System.Security.Claims;
using Humans.Auth.Contracts;
using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Backdoor.Data;
using Humans.Backdoor.Domain;
using Humans.Backdoor.OAuth;
using Humans.Backdoor.Services;
using Humans.Base.Constants;
using Humans.Notifications.Contracts;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using OpenIddict.Abstractions;

namespace Humans.Backdoor.Tests.Services;

public sealed class BackdoorConnectionServiceTests
{
    private readonly IBackdoorOAuthRepository _repository = Substitute.For<IBackdoorOAuthRepository>();
    private readonly IOpenIddictTokenManager _tokens = Substitute.For<IOpenIddictTokenManager>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly ISystemRoleService _callerRoles = Substitute.For<ISystemRoleService>();
    private FakeCurrentUserContext Caller { get; } = new();
    private readonly BackdoorConnectionService _sut;

    public BackdoorConnectionServiceTests()
    {
        _sut = new BackdoorConnectionService(
            _repository, Substitute.For<IOpenIddictAuthorizationManager>(), _tokens,
            Substitute.For<IBackdoorApiKeyService>(), Substitute.For<INotificationEmitter>(), _audit,
            TestBackdoorCaller.Create(Caller, _callerRoles), Substitute.For<IStringLocalizer<BackdoorResource>>(),
            NullLogger<BackdoorConnectionService>.Instance);
    }

    [HumansFact]
    public async Task Approve_InboxUnavailable_ReturnsAuditedIdentity()
    {
        var userId = Guid.NewGuid();
        var connectionId = Guid.NewGuid();
        var client = BackdoorOAuthClients.ClaudeTypedId;
        var authorizations = Substitute.For<IOpenIddictAuthorizationManager>();
        var keys = Substitute.For<IBackdoorApiKeyService>();
        var notices = Substitute.For<INotificationEmitter>();
        var localizer = Substitute.For<IStringLocalizer<BackdoorResource>>();
        localizer[Arg.Any<string>()].Returns(c => new LocalizedString(c.Arg<string>(), "notice"));
        localizer[Arg.Any<string>(), Arg.Any<object[]>()].Returns(c => new LocalizedString(c.Arg<string>(), "notice"));
        keys.MayConnectAsync(userId).Returns(true);
        var connection = new object();
        authorizations.CreateAsync(Arg.Any<ClaimsIdentity>(), userId.ToString(), client.ClientId,
                OpenIddictConstants.AuthorizationTypes.Permanent, Arg.Any<ImmutableArray<string>>())
            .Returns(connection);
        authorizations.GetIdAsync(connection).Returns(connectionId.ToString());
        notices.SendAsync(default!, default, default, default!, default!).ThrowsAsyncForAnyArgs(new InvalidOperationException("Inbox is unavailable"));
        var logger = new CapturingLogger<BackdoorConnectionService>();
        var service = new BackdoorConnectionService(_repository, authorizations, _tokens, keys, notices, _audit,
            TestBackdoorCaller.Create(Caller, _callerRoles), localizer, logger);

        var result = await service.ApproveAsync(userId, client, "https://humans.test");

        result.Should().NotBeNull();
        result!.GetAuthorizationId().Should().Be(connectionId.ToString());
        logger.Entries.Should().Contain(e => e.Message.Contains("Could not send approval notice", StringComparison.Ordinal));
        await _audit.Received(1).LogAsync(BackdoorAuditActions.BackdoorConnectionApproved,
            BackdoorAuditSubjectTypes.BackdoorConnection, connectionId, Arg.Any<string>(), userId, AuditSubjectTypes.User);
    }

    [HumansTheory]
    [Xunit.InlineData(RoleNames.Board, false)]
    [Xunit.InlineData(RoleNames.Admin, true)]
    public async Task Revoke_OtherOwner_RequiresAdmin(string role, bool allowed)
    {
        var connection = new BackdoorOAuthConnection
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Status = OpenIddictConstants.Statuses.Valid,
        };
        _repository.GetConnectionAsync(connection.Id, Arg.Any<CancellationToken>()).Returns(connection);
        var actorId = Guid.NewGuid();

        var result = await As(actorId, role).RevokeAsync(connection.Id);

        result.Should().Be(allowed);
        await _tokens.Received(allowed ? 1 : 0).RevokeByAuthorizationIdAsync(connection.Id.ToString(), Arg.Any<CancellationToken>());
        if (allowed)
            await _audit.Received().LogAsync(BackdoorAuditActions.BackdoorConnectionRevoked,
                BackdoorAuditSubjectTypes.BackdoorConnection, connection.Id, Arg.Any<string>(),
                connection.UserId, AuditSubjectTypes.User);
        else
            _audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansTheory]
    [Xunit.InlineData(RoleNames.Admin, 2, true)]
    [Xunit.InlineData(RoleNames.Board, 2, false)]
    [Xunit.InlineData("", 1, false)]
    public async Task List_Viewer_RestrictsConnections(string role, int count, bool mayManageOther)
    {
        var actorId = Guid.NewGuid();
        var mine = new BackdoorOAuthConnection
        {
            Id = Guid.NewGuid(),
            UserId = actorId,
            Status = OpenIddictConstants.Statuses.Valid,
        };
        var theirs = new BackdoorOAuthConnection
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Status = OpenIddictConstants.Statuses.Valid,
        };
        _repository.GetConnectionsAsync(Arg.Any<CancellationToken>()).Returns([mine, theirs]);

        var rows = await As(actorId, role).ListAsync();

        rows.Should().HaveCount(count);
        rows.Single(r => r.Id == mine.Id).ViewerMayManage.Should().BeTrue();
        if (count > 1)
            rows.Single(r => r.Id == theirs.Id).ViewerMayManage.Should().Be(mayManageOther);
    }

    private BackdoorConnectionService As(Guid userId, string role)
    {
        TestBackdoorCaller.SignIn(Caller, _callerRoles, userId, [role]);
        return _sut;
    }
}
