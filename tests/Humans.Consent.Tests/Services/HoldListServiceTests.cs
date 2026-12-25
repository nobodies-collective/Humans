using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Consent.Data;
using Humans.Consent.Domain;
using Humans.Consent.Services;
using Humans.Users.Contracts;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Consent.Tests.Services;

public sealed class HoldListServiceTests
{
    private readonly IHoldNameRepository _repo = Substitute.For<IHoldNameRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly Guid _callerId = Guid.NewGuid();
    private bool _isAdmin = true;

    private HoldListService BuildSut() => new(
        _repo,
        TestConsentCaller.Create(new FakeCurrentUserContext().AsUser(_callerId), () => _isAdmin),
        _audit,
        _users,
        new FakeClock(Instant.FromUnixTimeSeconds(1)));

    /// <summary>The Board reads the audit log but not the hold list.</summary>
    [HumansFact]
    public async Task AddAsync_AuditEntry_LeavesTheNameOut()
    {
        await BuildSut().AddAsync(" Zelda Quux ", "a private note");

        await _repo.Received(1).AddAsync(Arg.Is<HoldName>(h => h.Name == "Zelda Quux"), Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(ConsentAuditActions.HoldNameAdded, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Is<string>(d => !d.Contains("Quux") && !d.Contains("private")), _callerId);
    }

    [HumansFact]
    public async Task RemoveAsync_AlreadyGone_IsNotAudited()
    {
        (await BuildSut().RemoveAsync(Guid.NewGuid())).Should().BeFalse();

        _audit.ReceivedCalls().Should().BeEmpty();
    }

    /// <summary>A one-word entry matches many people, so it is nobody's personal data.</summary>
    [HumansFact]
    public async Task EraseForUserAsync_NamedPerson_DeletesOnlyTheirEntry()
    {
        var (person, named) = StubPersonOnTheList();

        await BuildSut().EraseForUserAsync(person, CancellationToken.None);

        await _repo.Received(1).DeleteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repo.Received(1).DeleteAsync(named.Id, Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task ContributeForUserAsync_NamedPerson_ExportsTheirEntry()
    {
        var (person, _) = StubPersonOnTheList();

        var slice = (await BuildSut().ContributeForUserAsync(person, CancellationToken.None)).Should().ContainSingle().Subject;

        slice.Data.Should().BeEquivalentTo(new[] { new { Name = "Quux, Zélda", Note = "a private note" } });
    }

    private (Guid Person, HoldName Named) StubPersonOnTheList()
    {
        var person = Guid.NewGuid();
        var named = new HoldName { Id = Guid.NewGuid(), Name = "Quux, Zélda", Note = "a private note" };
        _users.GetUserInfoAsync(person, Arg.Any<CancellationToken>()).Returns(
            UserInfo.Create(new User { Id = person, FirstName = "Zelda", LastName = "Quux Corge" }, [], [], null));
        _repo.GetAllAsync(Arg.Any<CancellationToken>()).Returns(
            [named, new HoldName { Id = Guid.NewGuid(), Name = "Quux" }, new HoldName { Id = Guid.NewGuid(), Name = "Xanthe Quux" }]);
        _repo.DeleteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        return (person, named);
    }

    [HumansFact]
    public async Task HoldList_NotAdmin_IsDenied()
    {
        _isAdmin = false;
        var sut = BuildSut();

        await ((Func<Task>)(() => sut.GetEntriesAsync())).Should().ThrowAsync<AccessDeniedException>();
        await ((Func<Task>)(() => sut.AddAsync("Zelda Quux", null))).Should().ThrowAsync<AccessDeniedException>();
        await ((Func<Task>)(() => sut.RemoveAsync(Guid.NewGuid()))).Should().ThrowAsync<AccessDeniedException>();
        _repo.ReceivedCalls().Should().BeEmpty();
    }
}
