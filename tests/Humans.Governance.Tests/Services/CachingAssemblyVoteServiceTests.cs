using AwesomeAssertions;
using Humans.Governance.Domain;
using Humans.Governance.Services.Dtos;
using Humans.Governance.Tests.Infrastructure;
using NodaTime;

namespace Humans.Governance.Tests.Services;

public sealed class CachingAssemblyVoteServiceTests : IDisposable
{
    private readonly AssemblyVoteServiceFixture _fx = new();

    public void Dispose() => _fx.Dispose();

    [HumansFact]
    public async Task GetVotesForMember_SecondRead_ServedFromMemory()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = _fx.Caller.AsMember();
        await _fx.Cached.GetVotesForMemberAsync();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        (await _fx.Cached.GetVotesForMemberAsync()).Single().IsOnRoster.Should().BeFalse();
    }

    [HumansFact]
    public async Task GetVotesForMember_AfterCastBallot_ShowsBallot()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = _fx.Caller.AsMember();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        (await _fx.Cached.GetVotesForMemberAsync()).Single().HasBallot.Should().BeFalse();
        (await _fx.Cached.GetOutstandingVotesAsync(userId, default)).Should().Equal(vote.Id);

        (await _fx.Cached.CastBallotAsync(vote.Id, AssemblyBallotChoice.Yes, null))
            .Should().Be(BallotSubmissionOutcome.Recorded);

        (await _fx.Cached.GetVotesForMemberAsync()).Single().HasBallot.Should().BeTrue();
        (await _fx.Cached.GetOutstandingVotesAsync(userId, default)).Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetVotesForMember_VoteClosedByRead_ShowsClosed()
    {
        var vote = await _fx.AddVoteAsync();
        _fx.Caller.AsMember();
        (await _fx.Cached.GetVotesForMemberAsync()).Single().Status.Should().Be(AssemblyVoteStatus.Open);
        _fx.Clock.Advance(Duration.FromDays(2));

        await _fx.Cached.GetVoteForMemberAsync(vote.Id);

        (await _fx.Cached.GetVotesForMemberAsync()).Single().Status.Should().Be(AssemblyVoteStatus.Closed);
    }

    [HumansFact]
    public async Task GetUpcomingAgendas_BoardReadFirst_MemberSeesAnnouncedOnly()
    {
        _fx.Caller.AsBoard();
        var assemblyId = (await _fx.Cached.CreateAssemblyAsync(new GeneralAssemblyDraft(
            _fx.Clock.GetCurrentInstant() + Duration.FromDays(15),
            "Online",
            new Dictionary<string, string>(StringComparer.Ordinal) { ["en"] = "Join at 18:00." })))!.Value;
        (await _fx.Cached.GetUpcomingAgendasAsync()).Select(a => a.Id).Should().Equal(assemblyId);
        (await _fx.Cached.GetAgendaAsync(assemblyId)).Should().NotBeNull();

        _fx.Caller.AsMember();
        (await _fx.Cached.GetUpcomingAgendasAsync()).Should().BeEmpty();
        (await _fx.Cached.GetAgendaAsync(assemblyId)).Should().BeNull();

        _fx.Caller.AsAdmin();
        await _fx.Cached.AnnounceAsync(assemblyId, IndicativeAudience.None);

        _fx.Caller.AsMember();
        (await _fx.Cached.GetUpcomingAgendasAsync()).Select(a => a.Id).Should().Equal(assemblyId);
        (await _fx.Cached.GetAgendaAsync(assemblyId)).Should().NotBeNull();
    }

    [HumansFact]
    public async Task GetOutstandingVotes_AfterMemberErased_Empties()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = _fx.Caller.AsMember();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        (await _fx.Cached.GetOutstandingVotesAsync(userId, default)).Should().Equal(vote.Id);

        await _fx.Service.EraseForUserAsync(userId, default);

        (await _fx.Cached.GetOutstandingVotesAsync(userId, default)).Should().BeEmpty();
    }
}
