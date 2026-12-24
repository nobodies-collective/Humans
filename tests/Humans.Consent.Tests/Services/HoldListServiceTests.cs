using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Base.Authorization;
using Humans.Consent.Data;
using Humans.Consent.Domain;
using Humans.Consent.Services;
using NodaTime;
using NodaTime.Testing;
using NSubstitute;

namespace Humans.Consent.Tests.Services;

public sealed class HoldListServiceTests
{
    private readonly IHoldNameRepository _repo = Substitute.For<IHoldNameRepository>();
    private readonly IAuditLogService _audit = Substitute.For<IAuditLogService>();
    private readonly Guid _callerId = Guid.NewGuid();
    private bool _isAdmin = true;

    private HoldListService BuildSut() => new(
        _repo,
        TestConsentCaller.Create(new FakeCurrentUserContext().AsUser(_callerId), () => _isAdmin),
        _audit,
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
