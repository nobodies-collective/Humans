using Humans.Auth.Contracts;
using Humans.Governance.Services;
using Humans.Users.Contracts;
using NSubstitute;

namespace Humans.Governance.Tests.Infrastructure;

/// <summary>Signs a test in as someone, holding exactly the named role.</summary>
internal sealed class TestGovernanceCaller
{
    private readonly HashSet<Guid> _signedIn = [];
    private readonly ISystemRoleService _roles;

    public TestGovernanceCaller(IUserService users, ISystemRoleService roles)
    {
        // First, so a test's own stub for an account wins.
        users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => ValueTask.FromResult(RecordOf(call.Arg<Guid>())));
        _roles = roles;
        Caller = new GovernanceCaller(Context, users, roles);
    }

    public readonly FakeCurrentUserContext Context = new();

    public readonly GovernanceCaller Caller;

    /// <summary>A bare account for anyone who signed in; null for everyone else.</summary>
    public UserInfo? RecordOf(Guid userId) =>
        _signedIn.Contains(userId) ? UserInfo.Create(new User { Id = userId }, [], [], null) : null;

    public Guid AsMember(Guid? userId = null) => SignIn(userId);

    public Guid AsBoard(Guid? userId = null) => SignIn(userId, board: true);

    public Guid AsAdmin(Guid? userId = null) => SignIn(userId, admin: true);

    public Guid AsUsersAdmin(Guid? userId = null) => SignIn(userId, usersAdmin: true);

    private Guid SignIn(Guid? userId, bool board = false, bool admin = false, bool usersAdmin = false)
    {
        var id = userId ?? Guid.NewGuid();
        _signedIn.Add(id);
        _roles.IsUserBoardMemberAsync(id, Arg.Any<CancellationToken>()).Returns(board);
        _roles.IsUserAdminAsync(id, Arg.Any<CancellationToken>()).Returns(admin);
        _roles.HasActiveRoleAsync(id, UsersRoles.UsersAdmin, Arg.Any<CancellationToken>()).Returns(usersAdmin);
        Context.AsUser(id);
        return id;
    }
}
