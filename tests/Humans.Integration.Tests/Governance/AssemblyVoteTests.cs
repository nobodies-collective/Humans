using System.Net;
using AwesomeAssertions;
using Humans.Email.Contracts;
using Humans.Governance.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Jobs;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using NSubstitute;

namespace Humans.Integration.Tests.Governance;

/// <summary>A binding vote through the pages, from the agenda to the shred.</summary>
public class AssemblyVoteTests(HumansTestDatabase database) : GovernanceTestBase(database)
{
    private const string AdminPages = "/Governance/Assembly/Admin";
    private const string Motion = "Approve the 2028 budget";

    private static readonly Instant StartsAt = Instant.FromUtc(2027, 3, 20, 18, 0);

    /// <summary>Governance-31: until the announcement, the agenda is only for Board and Admin.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Agenda_NotAnnounced_IsHiddenFromMembers()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var member = await SignInAsync(DevPersona.Volunteer);
        var (assemblyId, _) = await DraftMotionAsync(admin.Client);

        using (var early = await member.Client.GetAsync($"/Governance/Assembly/{assemblyId}"))
            early.StatusCode.Should().Be(HttpStatusCode.NotFound);

        await SubmitAsync(admin.Client, $"{AdminPages}/{assemblyId}/Announce", ("audience", nameof(IndicativeAudience.None)));

        (await MainOfAsync(member.Client, $"/Governance/Assembly/{assemblyId}")).Should().Contain(Motion);
    }

    /// <summary>Governance-30: an assembly that has agenda items stays.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Delete_AgendaHasItem_KeepsAssembly()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var (assemblyId, voteId) = await DraftMotionAsync(admin.Client);

        await SubmitAsync(admin.Client, $"{AdminPages}/{assemblyId}/Delete");

        (await ReadAsync(db => db.AssemblyVotes.Where(v => v.Id == voteId).Select(v => v.GeneralAssemblyId).SingleAsync()))
            .Should().Be(assemblyId);
    }

    /// <summary>Governance-32: once voting has opened the start time is fixed; the place is not.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Edit_VotingOpened_KeepsStartTime()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        await SignInAsync(DevPersona.Board);
        var (assemblyId, _) = await OpenMotionAsync(admin.Client);

        using (await admin.Client.PostFormAsync("/Governance", $"{AdminPages}/{assemblyId}/Edit",
                   ("StartsAt", "2027-04-20T19:00"), ("Location", "Barcelona")))
            (await AssemblyAsync(assemblyId)).StartsAt.Should().Be(StartsAt);

        await SubmitAsync(admin.Client, $"{AdminPages}/{assemblyId}/Edit", ("StartsAt", "2027-03-20T19:00"), ("Location", "Barcelona"));
        (await AssemblyAsync(assemblyId)).Location.Should().Be("Barcelona");
    }

    /// <summary>Governance-3: the voter list is fixed at the opening, so somebody approved later gets no ballot.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Ballot_ApprovedAfterOpening_IsRefused()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        await SignInAsync(DevPersona.Board);
        var member = await SignInAsync(DevPersona.Volunteer);
        var (_, voteId) = await OpenMotionAsync(admin.Client);
        await GrantTierAsync(member, MembershipTier.Asociado);

        using var response = await CastAsync(member.Client, voteId, AssemblyBallotChoice.Yes);

        response.Headers.Location!.ToString().Should().Contain("AccessDenied");
        (await ReadAsync(db => db.AssemblyBallots.CountAsync())).Should().Be(0);
    }

    /// <summary>Governance-10: while a vote is open nobody gets its counts, whatever their role.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Results_VoteOpen_GiveNobodyTotals()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var board = await SignInAsync(DevPersona.Board);
        var member = await SignInAsync(DevPersona.Volunteer);
        var (assemblyId, voteId) = await OpenMotionAsync(admin.Client);
        (await CastAsync(board.Client, voteId, AssemblyBallotChoice.No)).Dispose();

        foreach (var client in new[] { admin.Client, board.Client, member.Client })
        {
            using (var page = await client.GetAsync($"/Governance/Votes/{voteId}/Results"))
                page.StatusCode.Should().Be(HttpStatusCode.NotFound);
            using (var export = await client.GetAsync($"/Governance/Votes/{voteId}/Results.csv"))
                export.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await MainOfAsync(client, $"/Governance/Assembly/{assemblyId}/Results")).Should().NotContain(Totals(0, 1));
        }

        await StopAsync(admin.Client, assemblyId);
        (await MainOfAsync(member.Client, $"/Governance/Assembly/{assemblyId}/Results")).Should().Contain(Totals(0, 1));
    }

    /// <summary>Governance-8 and 9: the results page gives totals, the same to everybody, and nobody's ballot.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Results_VoteClosed_LookSameToEveryVoter()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var board = await SignInAsync(DevPersona.Board);
        var member = await SignInAsync(DevPersona.Volunteer);
        await GrantTierAsync(member, MembershipTier.Asociado);
        var (assemblyId, voteId) = await OpenMotionAsync(admin.Client);
        (await CastAsync(board.Client, voteId, AssemblyBallotChoice.Yes)).Dispose();
        (await CastAsync(member.Client, voteId, AssemblyBallotChoice.No)).Dispose();
        await StopAsync(admin.Client, assemblyId);

        var forBoard = await MainOfAsync(board.Client, $"/Governance/Assembly/{assemblyId}/Results");
        var forMember = await MainOfAsync(member.Client, $"/Governance/Assembly/{assemblyId}/Results");

        forBoard.Should().Contain(Totals(1, 1)).And.NotContain($"{member.Id}").And.NotContain($"{board.Id}");
        forMember.Should().Be(forBoard);
    }

    /// <summary>Governance-21: a ballot that is being written while an Admin stops the vote is counted if its voter is told so.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Ballot_SentWhileVoteStops_IsCounted()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var board = await SignInAsync(DevPersona.Board);
        var (assemblyId, voteId) = await OpenMotionAsync(admin.Client);

        Gate.Close();
        var cast = CastAsync(board.Client, voteId, AssemblyBallotChoice.Yes);
        await Gate.WaitForBallotAsync();
        var stop = StopAsync(admin.Client, assemblyId);
        // The stop must wait for the ballot; this leaves it time to go wrong.
        await Task.WhenAny(stop, Task.Delay(TimeSpan.FromSeconds(3)));
        Gate.Release();
        (await cast).Dispose();
        await stop;

        (await ReadAsync(db => db.AssemblyBallots.CountAsync())).Should().Be(1);
        (await MainOfAsync(board.Client, $"/Governance/Assembly/{assemblyId}/Results")).Should().Contain(Totals(1, 0));
    }

    /// <summary>Governance-13, 18 and 20: a vote nobody looked at closes at its announced time, counted, without older ballots.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task LapseJob_NobodyLooked_ClosesAtAnnouncedTime()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var board = await SignInAsync(DevPersona.Board);
        var (_, voteId) = await OpenMotionAsync(admin.Client);
        (await CastAsync(board.Client, voteId, AssemblyBallotChoice.Yes)).Dispose();
        (await CastAsync(board.Client, voteId, AssemblyBallotChoice.No)).Dispose();
        var closesAt = (await VoteAsync(voteId)).ClosesAt;

        Clock.Reset(closesAt + Duration.FromHours(5));
        await RunLapseJobAsync();

        var vote = await VoteAsync(voteId);
        vote.Status.Should().Be(AssemblyVoteStatus.Closed);
        vote.ClosedAt.Should().Be(closesAt);
        vote.ResultJson.Should().Contain("\"Failed\"");
        (await ReadAsync(db => db.AssemblyBallotHistories.CountAsync())).Should().Be(0);
    }

    /// <summary>Governance-33: one reminder on the day before, only to people who have not voted.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task LapseJob_DayBefore_RemindsNonVotersOnce()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var board = await SignInAsync(DevPersona.Board);
        var member = await SignInAsync(DevPersona.Volunteer);
        await GrantTierAsync(member, MembershipTier.Asociado);
        var (_, voteId) = await OpenMotionAsync(admin.Client);
        (await CastAsync(board.Client, voteId, AssemblyBallotChoice.Yes)).Dispose();

        Clock.Reset(StartsAt - Duration.FromHours(12));
        await RunLapseJobAsync();
        await RunLapseJobAsync();

        Email.ReceivedCalls()
            .Select(c => c.GetArguments()[0])
            .OfType<EmailMessage>()
            .Where(m => string.Equals(m.TemplateName, "general_assembly_vote_reminder", StringComparison.Ordinal))
            .Select(m => m.UserId)
            .Should().Equal(member.Id);
    }

    /// <summary>Governance-14 and 15: the choices go 41 days after the close, no earlier; who voted and the result stay.</summary>
    [HumansFact(Timeout = 120000)]
    public async Task Shred_FortyOneDaysLater_KeepsWhoVoted()
    {
        var admin = await SignInAsync(DevPersona.Admin);
        var board = await SignInAsync(DevPersona.Board);
        var (assemblyId, voteId) = await OpenMotionAsync(admin.Client);
        (await CastAsync(board.Client, voteId, AssemblyBallotChoice.Yes)).Dispose();
        await StopAsync(admin.Client, assemblyId);
        var closed = await VoteAsync(voteId);

        Clock.Reset(closed.ClosedAt!.Value + Duration.FromDays(41) - Duration.FromMinutes(1));
        await SubmitAsync(board.Client, $"{AdminPages}/{assemblyId}/ShredBallots");
        (await BallotAsync(voteId)).Choice.Should().Be(AssemblyBallotChoice.Yes);

        Clock.Reset(closed.ClosedAt!.Value + Duration.FromDays(41));
        await SubmitAsync(board.Client, $"{AdminPages}/{assemblyId}/ShredBallots");
        var shredded = await BallotAsync(voteId);
        shredded.Choice.Should().BeNull();
        shredded.Roster.UserId.Should().Be(board.Id);
        (await VoteAsync(voteId)).ResultJson.Should().Be(closed.ResultJson);
    }

    private static string Totals(int yes, int no) => $"data-ga-donut=\"{yes},{no},0\"";

    private async Task<(Guid AssemblyId, Guid VoteId)> DraftMotionAsync(HttpClient admin)
    {
        await SubmitAsync(admin, $"{AdminPages}/Create", ("StartsAt", "2027-03-20T19:00"), ("Location", "Madrid"));
        var assemblyId = await ReadAsync(db => db.GeneralAssemblies.Select(a => a.Id).SingleAsync());
        await SubmitAsync(admin, "/Governance/Votes/Admin/Create",
            ("GeneralAssemblyId", $"{assemblyId}"),
            ("AgendaOrder", "1"),
            ("ItemType", "Motion"),
            ("Kind", nameof(AssemblyVoteKind.YesNo)),
            ("RequiredMajority", nameof(RequiredMajority.Simple)),
            ("IndicativeAudience", nameof(IndicativeAudience.None)),
            ("BallotDisclosure", nameof(BallotDisclosure.BoardOnly)),
            ("OfficialCulture", "en"),
            ("Title[en]", Motion),
            ("OfficialText[en]", "The assembly approves the budget as sent."));
        return (assemblyId, await ReadAsync(db => db.AssemblyVotes.Select(v => v.Id).SingleAsync()));
    }

    private async Task<(Guid AssemblyId, Guid VoteId)> OpenMotionAsync(HttpClient admin)
    {
        var ids = await DraftMotionAsync(admin);
        await SubmitAsync(admin, $"{AdminPages}/{ids.AssemblyId}/OpenVoting", ("boardOnly", "false"));
        (await VoteAsync(ids.VoteId)).Status.Should().Be(AssemblyVoteStatus.Open);
        return ids;
    }

    private static Task<HttpResponseMessage> CastAsync(HttpClient voter, Guid voteId, AssemblyBallotChoice choice) =>
        voter.PostFormAsync("/Governance", $"/Governance/Votes/{voteId}/Ballot",
            ("VoteId", $"{voteId}"), ("Choice", $"{choice}"));

    private static Task StopAsync(HttpClient admin, Guid assemblyId) =>
        SubmitAsync(admin, $"{AdminPages}/{assemblyId}/StopVoting");

    private async Task RunLapseJobAsync()
    {
        using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AssemblyVoteLapseJob>().ExecuteAsync();
    }

    private Task<AssemblyVote> VoteAsync(Guid voteId) =>
        ReadAsync(db => db.AssemblyVotes.AsNoTracking().SingleAsync(v => v.Id == voteId));

    private Task<GeneralAssembly> AssemblyAsync(Guid assemblyId) =>
        ReadAsync(db => db.GeneralAssemblies.AsNoTracking().SingleAsync(a => a.Id == assemblyId));

    private Task<AssemblyBallot> BallotAsync(Guid voteId) =>
        ReadAsync(db => db.AssemblyBallots.AsNoTracking().Include(b => b.Roster).SingleAsync(b => b.VoteId == voteId));
}
