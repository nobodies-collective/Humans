using System.Security.Claims;
using AwesomeAssertions;
using Humans.Base.Constants;
using Humans.Email.Services;
using Humans.Email.Controllers;
using Humans.Users.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Email.Tests.Controllers;

/// <summary>
/// The per-member outbox pages: the member's own
/// at <c>/Email/Outbox</c>, the admin's at <c>/Email/Admin/{id}/Outbox</c>.
/// </summary>
public sealed class MemberOutboxControllerTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly IEmailOutboxManagement _outbox = Substitute.For<IEmailOutboxManagement>();

    private MemberOutboxController BuildController(Guid signedInAs, string? role = null)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, signedInAs.ToString())];
        if (role is not null)
            claims.Add(new(ClaimTypes.Role, role));
        return new MemberOutboxController(_users, _outbox)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")),
                },
            },
        };
    }

    private void GivenKnownUser(Guid id) =>
        _users.GetUserInfoAsync(id, Arg.Any<CancellationToken>()).Returns(new UserInfo(
            id, "Member", "en", Instant.FromUnixTimeSeconds(0),
            null, null, null, null, null, null,
            null, null, null, [], [], null));

    private static EmailOutboxMessageDto Message(Guid userId) => new(
        Guid.NewGuid(), "m@example.org", "Member", "Hello", "<p>Hi</p>", "welcome", userId,
        Base.Enums.EmailOutboxStatus.Sent, Instant.FromUnixTimeSeconds(1), null, 0, null);

    [HumansFact]
    public async Task MyOutbox_ShowsOnlyTheSignedInMembersMessages()
    {
        GivenKnownUser(UserId);
        _outbox.GetMessagesForUserAsync(UserId, false, Arg.Any<CancellationToken>()).Returns([Message(UserId)]);

        var result = await BuildController(UserId).MyOutbox();

        var view = result.Should().BeOfType<ViewResult>().Subject;
        view.ViewName.Should().Be("Outbox");
        view.Model.Should().BeAssignableTo<IList<EmailOutboxMessageDto>>().Which.Should().ContainSingle();
        await _outbox.Received(1).GetMessagesForUserAsync(UserId, false, Arg.Any<CancellationToken>());
        await _outbox.DidNotReceive().GetMessagesForUserAsync(
            Arg.Is<Guid>(g => g != UserId), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(RoleNames.Admin, true)]
    [InlineData(RoleNames.Board, false)]
    [InlineData(UsersRoles.UsersAdmin, false)]
    public async Task AdminOutbox_OnlyAdmin_ReadsContent(string role, bool readsContent)
    {
        var target = Guid.NewGuid();
        _outbox.GetMessagesForUserAsync(target, readsContent, Arg.Any<CancellationToken>()).Returns([Message(target)]);

        var controller = BuildController(UserId, role);
        var result = await controller.AdminOutbox(target);

        var view = result.Should().BeOfType<ViewResult>().Subject;
        view.ViewName.Should().Be("Outbox");
        view.Model.Should().BeAssignableTo<IList<EmailOutboxMessageDto>>().Which.Should().ContainSingle();
        ((object?)controller.ViewBag.HumanId).Should().Be(target);
        ((bool)controller.ViewBag.RowsOpen).Should().Be(readsContent);
    }
}
