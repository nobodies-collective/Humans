using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Governance.Domain;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Humans.Governance.Tests.Infrastructure;
using NodaTime;
using NSubstitute;

namespace Humans.Governance.Tests.Services;

/// <summary>Who may call what on <see cref="IAssemblyVoteService"/>.</summary>
public sealed class AssemblyVoteAccessTests : IDisposable
{
    private readonly AssemblyVoteServiceFixture _fx = new();

    private static readonly Guid Id = Guid.NewGuid();

    private static readonly Func<IAssemblyVoteService, Task>[] AdminOnly =
    [
        s => s.OpenAsync(Id), s => s.StopAsync(Id), s => s.ChangeSeatsAsync(Id, 2), s => s.CancelAsync(Id, "reason"),
        s => s.PeekAsync(Id), s => s.GetAnnouncementAsync(Id), s => s.MailAnnouncementToMeAsync(Id),
        s => s.AnnounceAsync(Id, IndicativeAudience.AllMembers), s => s.GetVotingOpenedAsync(Id),
        s => s.MailVotingOpenedToMeAsync(Id), s => s.OpenAgendaAsync(Id, false), s => s.MailAgendaOpenedAsync(Id),
        s => s.StopAgendaAsync(Id),
    ];

    private static readonly Func<IAssemblyVoteService, Task>[] AdminScreens =
    [
        s => s.GetAllForAdminAsync(), s => s.GetDraftAsync(Id), s => s.GetAssemblyDraftAsync(Id),
        s => s.GetBallotShredAsync(Id),
    ];

    private Func<IAssemblyVoteService, Task>[] BoardWrites()
    {
        var draft = _fx.DraftFor(
            new AssemblyVote { ClosesAt = _fx.Clock.GetCurrentInstant() + Duration.FromDays(1) }, AssemblyVoteKind.YesNo, []);
        var assembly = new GeneralAssemblyDraft(
            _fx.Clock.GetCurrentInstant() + Duration.FromDays(20), "Online", new Dictionary<string, string>(StringComparer.Ordinal));
        return
        [
            s => s.CreateDraftAsync(draft), s => s.UpdateDraftAsync(Id, draft), s => s.DeleteDraftAsync(Id),
            s => s.FindDraftProblemAsync(draft), s => s.PreFillTranslationsAsync(Id, ["es"]),
            s => s.CreateAssemblyAsync(assembly), s => s.UpdateAssemblyAsync(Id, assembly), s => s.DeleteAssemblyAsync(Id),
            s => s.PreFillAssemblyTranslationsAsync(Id, ["es"]), s => s.ShredBallotsAsync(Id),
        ];
    }

    public void Dispose() => _fx.Dispose();

    [HumansFact]
    public async Task AdminActions_CallerIsNotAdmin_AreDenied()
    {
        await AssertDeniedAsync(() => _fx.Caller.AsMember(), AdminOnly);
        await AssertDeniedAsync(() => _fx.Caller.AsBoard(), AdminOnly);
        await AssertDeniedAsync(() => _fx.Caller.Context.AsSystem("job"), AdminOnly);
        await AssertDeniedAsync(() => _fx.Caller.Context.AsNobody(), AdminOnly);
    }

    [HumansFact]
    public async Task BoardActions_CallerIsNotBoardOrAdmin_AreDenied()
    {
        var writes = BoardWrites();
        await AssertDeniedAsync(() => _fx.Caller.AsMember(), [.. writes, .. AdminScreens]);
        await AssertDeniedAsync(() => _fx.Caller.Context.AsNobody(), [.. writes, .. AdminScreens]);
        await AssertDeniedAsync(() => _fx.Caller.Context.AsSystem("job"), [.. writes, .. AdminScreens]);
    }

    [HumansFact]
    public async Task BoardActions_CallerIsBoardOrAdmin_AreAllowed()
    {
        foreach (var signIn in new Func<Guid?, Guid>[] { _fx.Caller.AsBoard, _fx.Caller.AsAdmin })
        {
            signIn(null);
            foreach (var call in (Func<IAssemblyVoteService, Task>[])[.. BoardWrites(), .. AdminScreens])
                await call(_fx.Service);
        }
    }

    [HumansFact]
    public async Task CastBallotAsync_NobodySignedIn_IsDenied()
    {
        var vote = await _fx.AddVoteAsync();

        await AssertDeniedAsync(() => _fx.Caller.Context.AsNobody(),
        [
            s => s.CastBallotAsync(vote.Id, AssemblyBallotChoice.Yes, null), s => s.GetVoteForMemberAsync(vote.Id),
            s => s.GetVotesForMemberAsync(),
        ]);

        _fx.Db.AssemblyBallots.Should().BeEmpty();
    }

    private async Task AssertDeniedAsync(Action signIn, IReadOnlyList<Func<IAssemblyVoteService, Task>> calls)
    {
        signIn();
        for (var i = 0; i < calls.Count; i++)
            await calls[i].Awaiting(call => call(_fx.Service)).Should().ThrowAsync<AccessDeniedException>("call {0} is guarded", i);
        _fx.Audit.ReceivedCalls().Should().BeEmpty();
    }
}
