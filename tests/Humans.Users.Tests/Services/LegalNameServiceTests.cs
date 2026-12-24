using AwesomeAssertions;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Consent.Contracts;
using Humans.Email.Contracts;
using Humans.Users.Contracts;
using Humans.Users.Data;
using Humans.Users.Data.Repositories;
using Humans.Users.Services;
using Humans.Users.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Humans.Users.Tests.Services;

public sealed class LegalNameServiceTests : ServiceTestHarness
{
    private readonly FakeCurrentUserContext _caller = new();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly UserRepository _repo;
    private readonly IUserManagement _users;
    private readonly Guid _member = Guid.NewGuid();
    private readonly Guid _reviewer = Guid.NewGuid();
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    public LegalNameServiceTests()
    {
        _repo = new UserRepository(DbFactory, Clock);
        _users = Substitute.For<IUserManagement>();
        _users.StubGetUserInfosFromDb(DbOptions);
        _users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => new ValueTask<UserInfo?>(ReadAsync(call.Arg<Guid>())));
        _roles.HasActiveRoleAsync(_reviewer, ConsentRoles.ConsentAdmin, Arg.Any<CancellationToken>()).Returns(true);

        var user = SeedUser(_member);
        (user.BurnerName, user.FirstName, user.LastName) = ("Sparkle", "Ana", "Garcia");
        Db.UserEmails.Add(new UserEmail
        {
            Id = Guid.NewGuid(),
            UserId = _member,
            Email = "ana@example.com",
            IsVerified = true,
            IsPrimary = true,
        });
        Db.Profiles.Add(new Profile { Id = Guid.NewGuid(), UserId = _member });
        Db.SaveChanges();
    }

    private async Task<UserInfo?> ReadAsync(Guid userId)
    {
        await using var db = new UsersDbContext(DbOptions);
        return await Substitute.For<IUserManagement>().StubGetUserInfoFromContext(db).GetUserInfoAsync(userId, Ct);
    }

    private LegalNameService Service(bool cleared = true) => TestLegalNames.Create(
        _repo, _users, TestLegalNames.Consent(cleared), TestUsersCaller.Create(_caller, _roles), _email, Notifier, AuditLog);

    private ProfileEditorService Editor(LegalNameService names) => new(
        _users, Substitute.For<IContactFieldService>(), names, NullLogger<ProfileEditorService>.Instance);

    private static ProfileSaveRequest Save(string first, string last) => new(
        "Sparkle", first, last, null, null, null, null, null, null, null, null, null,
        null, null, null, null, null, true, null, null, false);

    private async Task<User> StoredAsync()
    {
        await using var db = new UsersDbContext(DbOptions);
        return await db.Users.SingleAsync(u => u.Id == _member, Ct);
    }

    [HumansFact]
    public async Task SaveProfile_LockedNameChanged_Refuses()
    {
        var result = await Editor(Service()).SaveProfileAsync(_member, Save("Anna", "Garcia"), Ct);

        result.Succeeded.Should().BeFalse();
        result.ErrorKey.Should().Be(ProfileEditorService.LegalNameLockedErrorKey);
        await _users.DidNotReceiveWithAnyArgs().SaveProfileAsync(default, default!, default, Ct, default);
    }

    [HumansTheory]
    [InlineData(true, "Ana")]
    [InlineData(false, "Anna")]
    public async Task SaveProfile_NameKeptOrNotCleared_Saves(bool cleared, string first) =>
        (await Editor(Service(cleared)).SaveProfileAsync(_member, Save(first, "Garcia"), Ct)).Succeeded.Should().BeTrue();

    [HumansFact]
    public async Task ApproveAsync_ChangeRequest_AppliesTheName()
    {
        var service = Service();
        _caller.AsUser(_member);
        (await service.RequestChangeAsync(" Anna ", "Lopez", Ct)).Should().BeTrue();
        var request = (await service.GetReviewAsync(_member, Ct))!;
        (await StoredAsync()).FirstName.Should().Be("Ana");

        _caller.AsUser(_reviewer);
        (await service.ApproveAsync(request.Id, null, Ct)).Should().BeTrue();

        var stored = await StoredAsync();
        (stored.FirstName, stored.LastName).Should().Be(("Anna", "Lopez"));
        (await service.GetReviewAsync(_member, Ct)).Should().BeNull();
        await AuditLog.Received(1).LogAsync(UsersAuditActions.LegalNameApproved, Arg.Any<string>(), _member,
            Arg.Is<string>(t => !t.Contains("Anna")), _reviewer);
    }

    [HumansFact]
    public async Task ApproveAsync_RequestReplaced_ChangesNothing()
    {
        var service = Service();
        _caller.AsUser(_member);
        await service.RequestChangeAsync("Anna", "Garcia", Ct);
        var seen = (await service.GetReviewAsync(_member, Ct))!.Id;
        await service.RequestChangeAsync("Batman", "Garcia", Ct);

        _caller.AsUser(_reviewer);
        (await service.ApproveAsync(seen, null, Ct)).Should().BeFalse();

        (await StoredAsync()).FirstName.Should().Be("Ana");
    }

    [HumansFact]
    public async Task DeclineAsync_ChangeRequest_KeepsTheName()
    {
        var service = Service();
        _caller.AsUser(_member);
        await service.RequestChangeAsync("Anna", "Garcia", Ct);
        _caller.AsUser(_reviewer);

        (await service.DeclineAsync((await service.GetReviewAsync(_member, Ct))!.Id, Ct)).Should().BeTrue();

        (await StoredAsync()).FirstName.Should().Be("Ana");
        (await service.GetReviewsAsync(Ct)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task RequestChangeAsync_NotLocked_StoresNothing()
    {
        _caller.AsUser(_member);

        (await Service(cleared: false).RequestChangeAsync("Anna", "Garcia", Ct)).Should().BeFalse();

        Db.LegalNameReviews.Should().BeEmpty();
    }

    [HumansFact]
    public async Task AskForFixAsync_PressedTwice_TellsOnce()
    {
        var service = Service();
        _caller.AsUser(_reviewer);

        (await service.AskForFixAsync(_member, Ct)).Should().BeTrue();
        (await service.AskForFixAsync(_member, Ct)).Should().BeFalse();

        (await service.IsLockedAsync((await _users.GetUserInfoAsync(_member, Ct))!, Ct)).Should().BeFalse();
        await _email.Received(1).SendAsync(Arg.Is<EmailMessage>(m => m.TemplateName == "legal_name_fix"), Arg.Any<CancellationToken>());
        await Notifier.ReceivedWithAnyArgs(1).SendAsync(default!, default, default, default!, default!);
    }

    [HumansFact]
    public async Task ApproveAsync_FixedNameNotTheOneShown_StaysUnlocked()
    {
        var service = Service();
        _caller.AsUser(_reviewer);
        await service.AskForFixAsync(_member, Ct);
        var id = (await service.GetReviewAsync(_member, Ct))!.Id;

        (await service.ApproveAsync(id, "Someone Else", Ct)).Should().BeFalse();
        (await service.ApproveAsync(id, "Ana Garcia", Ct)).Should().BeTrue();

        (await service.IsLockedAsync((await _users.GetUserInfoAsync(_member, Ct))!, Ct)).Should().BeTrue();
    }

    [HumansFact]
    public async Task ReviewerActions_OrdinaryMember_Refused()
    {
        var service = Service();
        _caller.AsUser(_member);

        await service.Invoking(s => s.AskForFixAsync(_member, Ct)).Should().ThrowAsync<AccessDeniedException>();
        await service.Invoking(s => s.ApproveAsync(Guid.NewGuid(), null, Ct)).Should().ThrowAsync<AccessDeniedException>();
        await service.Invoking(s => s.DeclineAsync(Guid.NewGuid(), Ct)).Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansFact]
    public async Task EraseProfileExtras_PendingRequest_DeletesIt()
    {
        await Service().SaveRequestAsync(_member, "Anna", "Garcia", Ct);

        await _repo.EraseProfileExtrasForUserAsync(_member, Ct);

        Db.LegalNameReviews.Should().BeEmpty();
    }

    [HumansFact]
    public async Task AnonymizeForMerge_PendingRequest_DeletesIt()
    {
        await Service().SaveRequestAsync(_member, "Anna", "Garcia", Ct);

        await _repo.AnonymizeForMergeAsync(_member, Guid.NewGuid(), Clock.GetCurrentInstant(), Ct);

        Db.LegalNameReviews.Should().BeEmpty();
    }
}
