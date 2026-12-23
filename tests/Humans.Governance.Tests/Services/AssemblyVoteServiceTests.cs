using Humans.Base.Demo;
using Humans.Governance.Services.Demo;
using Microsoft.Extensions.Options;
using Humans.Base.ModelBinding;
using Humans.Governance.Contracts;
using Humans.Base.Extensions;
using AwesomeAssertions;
using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Humans.Base.Constants;
using Humans.Governance.Controllers;
using Humans.Governance.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Localization;
using Humans.Email.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Humans.Governance.Tests.Infrastructure;
using Humans.Notifications.Contracts;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using NSubstitute;

using Xunit;

namespace Humans.Governance.Tests.Services;

/// <summary>
/// Ballot casting/changing, lifecycle transitions, the lapse sweep, and GDPR erasure — see
/// <c>Docs/features/assembly-votes.md</c>'s Implementation checklist.
/// </summary>
public sealed class AssemblyVoteServiceTests : IDisposable
{
    public enum AdminOperation
    {
        Create,
        Edit,
        Delete,
        Open,
        Stop,
        Cancel,
        Peek,
        Ballots,
    }

    public enum MemberOperation
    {
        Index,
        Details,
        Ballot,
        Results,
        ResultsCsv,
    }

    private readonly AssemblyVoteServiceFixture _fx = new();

    public void Dispose() => _fx.Dispose();

    [HumansTheory]
    [InlineData("Secretary", 1)]
    [InlineData("Vocal", 2)]
    public async Task DemoElection_EditForm_SelectsCanonicalRole(string role, int seats)
    {
        var made = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var world = Substitute.For<IDemoWorld>();
        world.ActorUserId.Returns(Guid.NewGuid());
        world.MadeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
            Task.FromResult<IReadOnlyDictionary<string, Guid>>(made.Where(p => p.Key.StartsWith(call.Arg<string>(), StringComparison.Ordinal))
                .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal)));
        world.EnsureAsync(Arg.Any<string>(), Arg.Any<Func<Guid, CancellationToken, Task<bool>>>(),
            Arg.Any<Func<Guid, CancellationToken, Task<Guid>>>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            var key = call.Arg<string>();
            var ct = call.Arg<CancellationToken>();
            if (made.TryGetValue(key, out var existing)
                && await call.ArgAt<Func<Guid, CancellationToken, Task<bool>>>(1)(existing, ct)) return existing;
            return made[key] = await call.ArgAt<Func<Guid, CancellationToken, Task<Guid>>>(2)(Guid.NewGuid(), ct);
        });
        var story = new GovernanceDemoStory(_fx.Service, null!, FixedOrgTimeZone.Madrid, _fx.Clock);
        await story.TellAsync(world, CancellationToken.None);
        var localizer = new StringLocalizer<GovernanceResource>(new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions()), NullLoggerFactory.Instance));
        var controller = new GovernanceVotesAdminController(_fx.Users, _fx.Service, FixedOrgTimeZone.Madrid,
            localizer, NullLogger<GovernanceVotesAdminController>.Instance);
        var id = made["governance:item:" + (seats == 1 ? "secretary" : "vocales")];

        var view = (ViewResult)await controller.Edit(id);
        var model = (AssemblyVoteDraftFormViewModel)view.Model!;

        model.Role.Should().Be(role);
        model.Seats.Should().Be(seats);
        model.Title.Keys.Should().BeEquivalentTo(CultureCatalog.SupportedCultureCodes);
        _fx.Email.ReceivedCalls().Should().BeEmpty();
        _fx.Notifications.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task VoteList_AppliesItsDisplayOrder()
    {
        var userId = Guid.NewGuid();
        _fx.Users.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
            .Returns(UserInfo.Create(new User { Id = userId }, [], [], null));
        var now = Instant.FromUtc(2026, 10, 1, 0, 0);
        AssemblyVoteListItem Item(AssemblyVoteStatus status, int days) =>
            new(Guid.NewGuid(), "Vote", status, now + Duration.FromDays(days),
                false, false, new(0, 0, 0, 0, 0, 0, null));
        var closed = Item(AssemblyVoteStatus.Closed, 3);
        var early = Item(AssemblyVoteStatus.Open, 1);
        var late = Item(AssemblyVoteStatus.Open, 2);
        var votes = Substitute.For<IAssemblyVoteService>();
        votes.GetVotesForMemberAsync(userId, Arg.Any<CancellationToken>()).Returns([closed, early, late]);
        votes.GetAssembliesAsync(Arg.Any<CancellationToken>()).Returns([]);
        var context = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")),
            },
        };
        var controller = new GovernanceVotesController(_fx.Users, votes,
            Substitute.For<IStringLocalizer<GovernanceResource>>().AddFormatting(),
            NullLogger<GovernanceVotesController>.Instance)
        { ControllerContext = context };
        var view = (await controller.Index())
            .Should().BeOfType<ViewResult>().Subject;
        var ordered = view.Model.Should().BeOfType<AssemblyVoteListViewModel>().Subject.Votes;
        ordered.Select(v => v.Id).Should().Equal(closed.Id, late.Id, early.Id);
    }


    [HumansTheory]
    [InlineData("malformed")]
    [InlineData("missing-key")]
    [InlineData("blank")]
    [InlineData("abstain")]
    [InlineData("denied")]
    [InlineData("denied-malformed")]
    [InlineData("denied-duplicate")]
    public async Task BallotForm_MalformedRank_DoesNotReplaceTheStoredRanking(string scenario)
    {
        var vote = await _fx.AddVoteAsync(kind: AssemblyVoteKind.RankedChoice, options: [("b", 1), ("a", 0)]);
        var userId = Guid.NewGuid();
        _fx.Users.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
            .Returns(UserInfo.Create(new User { Id = userId }, [], [], null));
        var denied = scenario.StartsWith("denied", StringComparison.Ordinal);
        if (!denied)
        {
            await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
            await _fx.Service.CastBallotAsync(vote.Id, userId, AssemblyBallotChoice.Ranked, ["a", "b"]);
        }
        var historyBefore = await _fx.Db.AssemblyBallotHistories.CountAsync();
        _fx.Audit.ClearReceivedCalls();
        var localizer = Substitute.For<IStringLocalizer<GovernanceResource>>().AddFormatting();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")),
        };
        var controller = new GovernanceVotesController(_fx.Users, _fx.Service, localizer,
            NullLogger<GovernanceVotesController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, Substitute.For<ITempDataProvider>()),
            Url = Substitute.For<IUrlHelper>(),
        };
        var abstain = string.Equals(scenario, "abstain", StringComparison.Ordinal);
        var missingKey = string.Equals(scenario, "missing-key", StringComparison.Ordinal);
        var malformed = missingKey || string.Equals(scenario, "malformed", StringComparison.Ordinal)
            || string.Equals(scenario, "denied-malformed", StringComparison.Ordinal);
        if (malformed || abstain) controller.ModelState.AddModelError(
            missingKey ? "RankedOptions[1].OptionKey" : "RankedOptions[1].Selection", "Invalid value.");
        var form = new AssemblyBallotFormViewModel
        {
            VoteId = vote.Id,
            Choice = abstain ? AssemblyBallotChoice.Abstain : AssemblyBallotChoice.Ranked,
            RankedOptions = [new() { OptionKey = "a", Selection = 1 }, new() { OptionKey = "b", Selection = null }],
        };

        if (missingKey) form.RankedOptions[1].OptionKey = null!; // MVC can bind an empty non-nullable string as null.
        if (string.Equals(scenario, "denied-duplicate", StringComparison.Ordinal)) form.RankedOptions[1].Selection = 1;

        var result = await controller.Ballot(vote.Id, form);

        if (denied)
        {
            result.Should().BeOfType<ForbidResult>();
            (await _fx.Db.AssemblyBallots.CountAsync()).Should().Be(0);
            _fx.Audit.ReceivedCalls().Should().BeEmpty();
            return;
        }
        var ballot = await _fx.Db.AssemblyBallots.AsNoTracking().SingleAsync();
        if (malformed)
        {
            ballot.Revision.Should().Be(1);
            ballot.Ranking.Should().Equal("a", "b");
            var redisplayed = result.Should().BeOfType<ViewResult>().Which.Model
                .Should().BeOfType<AssemblyVoteDetailViewModel>().Which;
            redisplayed.SelectedChoice.Should().Be(AssemblyBallotChoice.Ranked);
            redisplayed.RankedOptions.Select(option => option.OptionKey).Should().Equal("a", "b");
            controller.TempData[TempDataKeys.ErrorMessage].Should().Be("Governance_Votes_BallotInvalid");
            (await _fx.Db.AssemblyBallotHistories.CountAsync()).Should().Be(historyBefore);
            _fx.Audit.ReceivedCalls().Should().BeEmpty();
        }
        else
        {
            result.Should().BeOfType<RedirectToActionResult>();
            ballot.Revision.Should().Be(2);
            ballot.Choice.Should().Be(form.Choice);
            if (abstain) ballot.Ranking.Should().BeNull();
            else ballot.Ranking.Should().Equal("a");
        }
    }

    [HumansFact]
    public async Task CastBallotAsync_RosterMember_Records()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        outcome.Should().Be(BallotSubmissionOutcome.Recorded);
        var ballot = await _fx.Db.AssemblyBallots
            .FirstAsync(b => b.VoteId == vote.Id);
        ballot.Revision.Should().Be(1);
        ballot.Choice.Should().Be(AssemblyBallotChoice.Yes);
        await _fx.NotificationResolve.Received(1).ResolveBySourceAsync(
            userId, GovernanceNotificationSources.AssemblyVoteOpened, CancellationToken.None, vote.Id.ToString());
    }

    [HumansFact]
    public async Task CastBallotAsync_NotificationFailure_DoesNotLoseRecordedBallot()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        _fx.NotificationResolve.ResolveBySourceAsync(userId, GovernanceNotificationSources.AssemblyVoteOpened,
                Arg.Any<CancellationToken>(), vote.Id.ToString())
            .Returns(Task.FromException(new InvalidOperationException("inbox unavailable")));

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        outcome.Should().Be(BallotSubmissionOutcome.Recorded);
        (await _fx.Db.AssemblyBallots.CountAsync()).Should().Be(1);
    }

    [HumansFact]
    public async Task CastBallotAsync_NonRosterMember_IsRejected()
    {
        var vote = await _fx.AddVoteAsync();

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, Guid.NewGuid(), AssemblyBallotChoice.Yes, null);

        outcome.Should().Be(BallotSubmissionOutcome.NotOnRoster);
        await _fx.NotificationResolve.DidNotReceiveWithAnyArgs().ResolveBySourceAsync(default, default!);
        (await _fx.Db.AssemblyBallots.CountAsync()).Should().Be(0);
    }

    [HumansFact]
    public async Task CastBallotAsync_ChangingBallot_BumpsRevisionKeepsOriginalCastAt()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);
        var firstCastAt = (await _fx.Db.AssemblyBallots
            .AsNoTracking()
            .FirstAsync(b => b.VoteId == vote.Id)).CastAt;

        _fx.Clock.AdvanceHours(1);
        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.No, null);

        outcome.Should().Be(BallotSubmissionOutcome.Recorded);
        var ballot = await _fx.Db.AssemblyBallots
            .AsNoTracking()
            .Include(b => b.History)
            .FirstAsync(b => b.VoteId == vote.Id);
        ballot.Revision.Should().Be(2);
        ballot.Choice.Should().Be(AssemblyBallotChoice.No);
        ballot.CastAt.Should().Be(firstCastAt);
        ballot.UpdatedAt.Should().Be(_fx.Clock.GetCurrentInstant());
        ballot.History.Should().HaveCount(2);
        ballot.History.Select(h => h.Revision).Should().BeEquivalentTo([1, 2]);

        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyBallotCast,
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), userId,
            Arg.Any<Guid?>(), Arg.Any<string?>());
        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyBallotChanged,
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), userId,
            Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task StopAsync_ChangedBallot_DeletesHistoryKeepsBallot()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        await _fx.Service.CastBallotAsync(vote.Id, userId, AssemblyBallotChoice.Yes, null);
        await _fx.Service.CastBallotAsync(vote.Id, userId, AssemblyBallotChoice.No, null);

        await _fx.Service.StopAsync(vote.Id, Guid.NewGuid());

        (await _fx.Db.AssemblyBallotHistories.AsNoTracking().CountAsync()).Should().Be(0);
        (await _fx.Db.AssemblyBallots.AsNoTracking().SingleAsync(b => b.VoteId == vote.Id))
            .Choice.Should().Be(AssemblyBallotChoice.No);
    }

    [HumansFact]
    public async Task CastBallotAsync_AuditEntry_NamesVoterButNeverTheChoice()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        await _fx.Audit.Received().LogAsync(
            GovernanceAuditActions.AssemblyBallotCast,
            Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Is<string>(d => !d.Contains("Yes", StringComparison.Ordinal)),
            userId, Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task CastBallotAsync_AuditEntry_NamesTheVoteNeverTheBallotRow()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        // An audit row keeps its ActorUserId forever, so naming the ballot id would leave a
        // permanent join from an erased person to the row holding their choice.
        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyBallotCast,
            "AssemblyVote", vote.Id, Arg.Any<string>(), userId,
            Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task CreateDraftAsync_WithAnOverlongOptionKey_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(
            vote, AssemblyVoteKind.RankedChoice, ["a", new string('k', 101)]);

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull(
            "the key column is varchar(100) — an over-long key is a validation message, not a 500");
    }

    [HumansFact]
    public async Task CreateDraftAsync_WithAnOverlongTitle_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []) with
        {
            Title = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["en"] = new string('t', 201),
            },
        };

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull(
            "the title is copied into the email subject and the notification title, both bounded, "
            + "and those writes happen after the vote is irreversibly Open");
    }

    [HumansFact]
    public async Task CreateDraftAsync_WithAnOverlongTranslatedTitle_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []) with
        {
            Title = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["en"] = "Test vote",
                ["es"] = new string('t', 201),
            },
        };

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull(
            "every culture's title is a subject line — the official one is not the only one sent");
    }

    [HumansFact]
    public async Task FindDraftProblemAsync_NoAssembly_Refuses()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []) with { GeneralAssemblyId = null };

        (await _fx.Service.FindDraftProblemAsync(draft))
            .Should().Be("A vote must be an agenda item of a General Assembly.");
    }

    [HumansFact]
    public async Task FindDraftProblemAsync_EmptyOfficialText_NamesTheText()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []);

        (await _fx.Service.FindDraftProblemAsync(draft)).Should().BeNull();
        (await _fx.Service.FindDraftProblemAsync(
                draft with { OfficialText = new Dictionary<string, string>(StringComparer.Ordinal) }))
            .Should().Be($"The text is empty in the official language ({draft.OfficialCulture}).");
    }

    [HumansTheory]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("//example.org/motion", false)]
    [InlineData("https://example.org/motion?q=1#text", true)]
    [InlineData("  http://example.org/motion  ", true)]
    [InlineData(null, true)]
    public async Task DraftInformationLinks_RequireAbsoluteWebUrls(string? url, bool accepted)
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []) with { InfoUrl = url };
        var (created, _) = await _fx.Service.CreateDraftAsync(draft, Guid.NewGuid());
        created.HasValue.Should().Be(accepted);
        var result = await _fx.Service.UpdateDraftAsync(vote.Id, draft, Guid.NewGuid());
        result.Should().Be(accepted ? AssemblyVoteActionResult.Ok : AssemblyVoteActionResult.Invalid);
        var stored = await _fx.Service.GetDraftAsync(vote.Id);
        stored!.InfoUrl.Should().Be(accepted ? url?.Trim() : null);
    }

    [HumansTheory]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("data:text/html,test", null)]
    [InlineData("https://example.org/motion", "https://example.org/motion")]
    public async Task MemberInformationLinks_FilterUnsafeStoredUrlsWithoutChangingTheRecord(string url, string? expected)
    {
        var vote = await _fx.AddVoteAsync();
        _fx.Db.AssemblyVotes.Attach(vote);
        vote.InfoUrl = url;
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();

        var detail = await _fx.Service.GetVoteForMemberAsync(vote.Id, Guid.NewGuid());

        detail!.InfoUrl.Should().Be(expected);
        (await _fx.Service.GetDraftAsync(vote.Id))!.InfoUrl.Should().Be(url);
    }

    [HumansFact]
    public async Task CreateDraftAsync_WithAnOverlongInfoUrl_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []) with
        {
            InfoUrl = "https://example.org/" + new string('u', 2000),
        };

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull(
            "the InfoUrl column is varchar(2000) — an over-long link is a validation message, not a 500");
    }

    [HumansFact]
    public async Task CreateDraftAsync_WithAnOverlongOfficialCulture_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []) with
        {
            OfficialCulture = new string('x', 11),
        };

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull("the OfficialCulture column is varchar(10)");
    }

    [HumansFact]
    public async Task CreateDraftAsync_OnARankedDraftRequiringTwoThirds_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.RankedChoice, ["a", "b"]) with
        {
            RequiredMajority = RequiredMajority.TwoThirds,
        };

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull(
            "instant runoff has no 2/3 rule, so the pair would store an acta claiming a "
            + "threshold the count never applied");
    }

    [HumansFact]
    public async Task CreateDraftAsync_WithAnUndefinedKind_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []) with
        {
            Kind = (AssemblyVoteKind)99,
        };

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull(
            "an undefined kind stores no options but counts as instant-runoff, which opens a vote nobody can win");
    }

    [HumansFact]
    public async Task UpsertBallotAsync_OnAVoteThatHasClosed_WritesNothing()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        var roster = await _fx.AddRosterRowAsync(vote.Id, Guid.NewGuid(), isOfficial: true);

        var ballot = await _fx.Repository.UpsertBallotAsync(
            vote.Id, roster.Id, AssemblyBallotChoice.Yes, null, _fx.Clock.GetCurrentInstant());

        ballot.Should().BeNull("closure persists the closed status before it counts the ballots");
        _fx.Db.AssemblyBallots.Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetResultsAsync_CloseNeverStoredResult_FinishesClose()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        var userId = Guid.NewGuid();
        var roster = await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, roster.Id, AssemblyBallotChoice.Yes);

        // Long enough ago that no request could still be finishing this close.
        _fx.Clock.AdvanceMinutes(10);

        var results = await _fx.Service.GetResultsAsync(vote.Id);

        results.Should().NotBeNull("a process that died between the two writes must not leave the page blank forever");
        (await _fx.Db.AssemblyVotes.SingleAsync(v => v.Id == vote.Id)).ResultJson.Should().NotBeNull();
    }

    [HumansFact]
    public async Task GetResultsAsync_CloseNeverStoredResult_StillAuditsStop()
    {
        var adminId = Guid.NewGuid();
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        vote.ClosedByUserId = adminId;
        _fx.Db.AssemblyVotes.Update(vote);
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();
        _fx.Clock.AdvanceMinutes(10);

        await _fx.Service.GetResultsAsync(vote.Id);

        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyVoteStopped, GovernanceAuditSubjectTypes.AssemblyVote, vote.Id,
            Arg.Any<string>(), adminId);
    }

    [HumansFact]
    public async Task ContributeForUserAsync_IncludesTheVotesAnOfficerRanAndPeekedAt()
    {
        var officer = Guid.NewGuid();
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);

        var tracked = await _fx.Db.AssemblyVotes.SingleAsync(
            v => v.Id == vote.Id);
        tracked.OpenedByUserId = officer;
        tracked.ClosedByUserId = officer;
        _fx.Db.AssemblyVotePeeks.Add(new AssemblyVotePeek
        {
            Id = Guid.NewGuid(),
            VoteId = vote.Id,
            AdminUserId = officer,
            PeekedAt = _fx.Clock.GetCurrentInstant(),
        });
        await _fx.Db.SaveChangesAsync();

        var slices = await _fx.Service.ContributeForUserAsync(
            officer, CancellationToken.None);

        // The officer is on no roster, so the voting-record slice is empty — without the
        // actor slice their activity would be missing from the export entirely.
        var actions = slices.Should()
            .ContainSingle(s => s.SectionName == AssemblyVoteService.AssemblyVoteActions)
            .Which.Data;
        var json = System.Text.Json.JsonSerializer.Serialize(actions);
        json.Should().Contain("Opened").And.Contain("Closed");

        // Instants are serialized by the export's plain System.Text.Json options, which know
        // nothing about NodaTime: an unformatted Instant lands in the file as "{}".
        json.Should().MatchRegex("\"PeekedAt\":\"[0-9]{4}-");
        json.Should().MatchRegex("\"ClosedAt\":\"[0-9]{4}-");
    }

    [HumansFact]
    public async Task ContributeForUserAsync_WritesBallotTimestampsAsText()
    {
        var vote = await _fx.AddVoteAsync();
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        var slices = await _fx.Service.ContributeForUserAsync(
            userId, CancellationToken.None);

        var json = System.Text.Json.JsonSerializer.Serialize(
            slices.Single(x => string.Equals(
                x.SectionName, AssemblyVoteService.AssemblyVotes, StringComparison.Ordinal)).Data);
        json.Should().MatchRegex("\"CastAt\":\"[0-9]{4}-");
        json.Should().MatchRegex("\"ClosesAt\":\"[0-9]{4}-");
        json.Should().MatchRegex("\"RecordedAt\":\"[0-9]{4}-");
    }

    [HumansFact]
    public async Task CastBallotAsync_VoteNotOpen_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        outcome.Should().Be(BallotSubmissionOutcome.VoteNotOpen);
    }

    [HumansFact]
    public async Task CastBallotAsync_RankedVote_DuplicateKeysInRanking_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1)]);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Ranked, ["a", "a"]);

        outcome.Should().Be(BallotSubmissionOutcome.InvalidBallot);
    }

    [HumansFact]
    public async Task CastBallotAsync_RankedVote_UnknownOptionKey_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1)]);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Ranked, ["a", "nonexistent"]);

        outcome.Should().Be(BallotSubmissionOutcome.InvalidBallot);
    }

    [HumansFact]
    public async Task CastBallotAsync_YesNoVote_RankedChoice_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(kind: AssemblyVoteKind.YesNo);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Ranked, ["a"]);

        outcome.Should().Be(BallotSubmissionOutcome.InvalidBallot);
    }

    [HumansFact]
    public async Task CastBallotAsync_RankedVote_YesChoice_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1)]);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        outcome.Should().Be(BallotSubmissionOutcome.InvalidBallot);
    }

    [HumansTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CastBallotAsync_OneCandidate_StoresYesNoAsRanking(bool yes)
    {
        var choice = yes ? AssemblyBallotChoice.Yes : AssemblyBallotChoice.No;
        string[] ranking = yes ? ["a"] : [];
        var vote = await _fx.AddVoteAsync(kind: AssemblyVoteKind.RankedChoice, options: [("a", 0)]);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(vote.Id, userId, choice, null);

        outcome.Should().Be(BallotSubmissionOutcome.Recorded);
        var ballot = await _fx.Db.AssemblyBallots.AsNoTracking().SingleAsync();
        ballot.Choice.Should().Be(AssemblyBallotChoice.Ranked);
        ballot.Ranking.Should().Equal(ranking);
    }

    [HumansFact]
    public async Task CastBallotAsync_RankedVote_PartialRanking_IsAccepted()
    {
        var vote = await _fx.AddVoteAsync(
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1), ("c", 2)]);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Ranked, ["b"]);

        outcome.Should().Be(BallotSubmissionOutcome.Recorded);
    }

    [HumansFact]
    public async Task Read_AfterClosesAtPasses_SettlesVoteWithoutLapseJob()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5));
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        _fx.Clock.AdvanceMinutes(10);

        var detail = await _fx.Service.GetVoteForMemberAsync(
            vote.Id, userId);

        detail!.Status.Should().Be(AssemblyVoteStatus.Closed);
        var stored = await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Closed);
        stored.ResultJson.Should().NotBeNull();
        stored.ClosedByUserId.Should().BeNull();
    }

    [HumansFact]
    public async Task Read_TwiceAfterLapse_StoresResultOnce()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5));
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        _fx.Clock.AdvanceMinutes(10);

        await _fx.Service.GetVoteForMemberAsync(vote.Id, userId);
        var firstResultJson = (await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id)).ResultJson;

        _fx.Clock.AdvanceMinutes(5);
        await _fx.Service.GetVoteForMemberAsync(vote.Id, userId);

        var secondResultJson = (await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id)).ResultJson;
        secondResultJson.Should().Be(firstResultJson);
        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyVoteClosed,
            Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task RunLapseAndReminderSweepAsync_ClosesLapsedVotes()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5));
        _fx.Clock.AdvanceMinutes(10);

        var closedCount = await _fx.Service.RunSweepAsync(
);

        closedCount.Should().Be(1);
        var stored = await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Closed);
    }

    [HumansFact]
    public async Task StopAsync_AlreadyClosed_ReturnsWrongState()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);

        var result = await _fx.Service.StopAsync(
            vote.Id, Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.WrongState);
    }

    [HumansFact]
    public async Task StopAsync_AlreadyCancelled_ReturnsWrongState()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Cancelled);

        var result = await _fx.Service.StopAsync(
            vote.Id, Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.WrongState);
    }

    [HumansFact]
    public async Task CancelAsync_AlreadyClosed_ReturnsWrongState()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);

        var result = await _fx.Service.CancelAsync(
            vote.Id, "reason", Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.WrongState);
    }

    [HumansFact]
    public async Task ChangeSeatsAsync_OpenElection_CountsCastBallotsForNewSeats()
    {
        var vote = await _fx.AddVoteAsync(
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1), ("c", 2)]);
        for (var i = 0; i < 3; i++)
        {
            var voter = Guid.NewGuid();
            await _fx.AddRosterRowAsync(vote.Id, voter, isOfficial: true);
            await _fx.Service.CastBallotAsync(vote.Id, voter, AssemblyBallotChoice.Ranked, ["a", "b"]);
        }
        _fx.Db.ChangeTracker.Clear();

        (await _fx.Service.ChangeSeatsAsync(vote.Id, 2, Guid.NewGuid())).Should().Be(AssemblyVoteActionResult.Ok);
        _fx.Db.ChangeTracker.Clear();

        var (_, elections, _) = await _fx.Service.PeekAsync(vote.Id, Guid.NewGuid());
        elections!.Official.Branches.Single().Count.Elected.Should().BeEquivalentTo(["a", "b"]);
    }

    [HumansFact]
    public async Task ChangeSeatsAsync_DraftVote_ReturnsWrongState()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft, kind: AssemblyVoteKind.RankedChoice);

        var result = await _fx.Service.ChangeSeatsAsync(vote.Id, 2, Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.WrongState);
    }

    [HumansFact]
    public async Task CastBallotAsync_OnCancelledVote_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Cancelled);
        var userId = Guid.NewGuid();
        await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, userId, AssemblyBallotChoice.Yes, null);

        outcome.Should().Be(BallotSubmissionOutcome.VoteNotOpen);
    }

    [HumansFact]
    public async Task OpenAsync_NonDraftVote_ReturnsWrongStateAndNeverReopens()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);

        var (result, _) = await _fx.Service.OpenAsync(
            vote.Id, Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.WrongState);
    }

    [HumansFact]
    public async Task EraseForUserAsync_TombstonesRosterRow_AndLeavesTheStoredResultIntact()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        var userId = Guid.NewGuid();
        var roster = await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, roster.Id, AssemblyBallotChoice.Yes);

        // Close the vote for real so it carries a stored result to protect.
        _fx.Db.ChangeTracker.Clear();
        var stored = await _fx.Db.AssemblyVotes.FirstAsync(v => v.Id == vote.Id);
        stored.ResultJson = "{\"official\":{}}";
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();

        await _fx.Service.EraseForUserAsync(userId, CancellationToken.None);

        var rosterAfter = await _fx.Db.AssemblyVoteRosterEntries
            .AsNoTracking()
            .FirstAsync(r => r.Id == roster.Id);
        rosterAfter.UserId.Should().BeNull();

        var voteAfter = await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id);
        voteAfter.ResultJson.Should().Be("{\"official\":{}}");

        var ballotAfter = await _fx.Db.AssemblyBallots
            .AsNoTracking()
            .FirstAsync(b => b.RosterId == roster.Id);
        ballotAfter.Choice.Should().Be(AssemblyBallotChoice.Yes);
    }

    [HumansFact]
    public void ErasureDeclaration_DeclaresPartialRetentionForAssemblyVotes()
    {
        _fx.Service.ErasureDeclaration.Should().ContainKey(
            AssemblyVoteService.AssemblyVotes);
    }

    // An elapsed vote is closed for every purpose, admin actions included.

    [HumansFact]
    public async Task CancelAsync_AfterClosesAtPasses_IsRejectedAndTheStoredResultSurvives()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5));
        var userId = Guid.NewGuid();
        var roster = await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, roster.Id, AssemblyBallotChoice.Yes);

        _fx.Clock.AdvanceMinutes(10);

        var result = await _fx.Service.CancelAsync(
            vote.Id, "changed our minds", Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.WrongState);
        var stored = await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Closed);
        stored.ResultJson.Should().NotBeNull();
        stored.CancelReason.Should().BeNull();
    }

    [HumansFact]
    public async Task StopAsync_AfterClosesAtPasses_IsRejectedWithoutAdminAttribution()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5));
        var adminId = Guid.NewGuid();

        _fx.Clock.AdvanceMinutes(10);

        var result = await _fx.Service.StopAsync(
            vote.Id, adminId);

        result.Should().Be(AssemblyVoteActionResult.WrongState);
        var stored = await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Closed);
        stored.ClosedByUserId.Should().BeNull();
    }

    [HumansTheory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task DraftForm_MalformedKind_DoesNotCreateOrReplaceRankedOptions(bool edit, bool malformed)
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft,
            kind: AssemblyVoteKind.RankedChoice, options: [("a", 0), ("b", 1)]);
        var draft = _fx.DraftFor(vote, AssemblyVoteKind.RankedChoice, ["a", "b"]);
        var model = AssemblyVoteDraftFormViewModel.FromDraft(vote.Id,
            draft with { Options = [.. draft.Options.Reverse()] }, FixedOrgTimeZone.Madrid.Zone);
        model.Options.Select(option => option.Key).Should().Equal("a", "b");
        model.ItemType = null; // Kind posted as its own field, not through the item type.
        model.Kind = AssemblyVoteKind.YesNo; // The default left by a failed Kind binding is itself valid.
        var actorId = Guid.NewGuid();
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actorId.ToString())], "test")),
        };
        _fx.Users.GetUserInfoAsync(actorId, Arg.Any<CancellationToken>())
            .Returns(UserInfo.Create(new User { Id = actorId }, [], [], null));
        var controller = new GovernanceVotesAdminController(_fx.Users, _fx.Service, FixedOrgTimeZone.Madrid,
            Substitute.For<IStringLocalizer<GovernanceResource>>(), NullLogger<GovernanceVotesAdminController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, Substitute.For<ITempDataProvider>()),
        };
        if (malformed) controller.ModelState.AddModelError(nameof(model.Kind), "Invalid value.");
        _fx.Audit.ClearReceivedCalls();

        var result = edit
            ? await controller.Edit(vote.Id, model, null)
            : await controller.Create(model, null);

        if (malformed) result.Should().BeOfType<ViewResult>().Which.Model.Should().BeSameAs(model);
        else result.Should().BeOfType<RedirectToActionResult>();
        (await _fx.Db.AssemblyVotes.CountAsync()).Should().Be(1);
        var stored = await _fx.Db.AssemblyVotes.AsNoTracking().SingleAsync();
        stored.Kind.Should().Be(malformed ? AssemblyVoteKind.RankedChoice : AssemblyVoteKind.YesNo);
        var keys = await _fx.Db.AssemblyVoteOptions.AsNoTracking().Where(o => o.VoteId == vote.Id)
            .Select(o => o.Key).ToListAsync();
        keys.Should().BeEquivalentTo(malformed ? ["a", "b"] : []);
        if (malformed) _fx.Audit.ReceivedCalls().Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData(false, "Kind", true)]
    [InlineData(true, "Kind", true)]
    [InlineData(false, "RequiredMajority", false)]
    [InlineData(true, "RequiredMajority", false)]
    [InlineData(false, "IndicativeAudience", false)]
    [InlineData(true, "IndicativeAudience", false)]
    [InlineData(false, "BallotDisclosure", false)]
    [InlineData(true, "BallotDisclosure", false)]
    [InlineData(false, "OfficialCulture", false)]
    [InlineData(true, "OfficialCulture", false)]
    [InlineData(false, "", false)]
    [InlineData(true, "", false)]
    [InlineData(false, "", true)]
    [InlineData(true, "", true)]
    public async Task Draft_forms_require_explicit_voting_rules_and_binding_culture(bool edit, string omitted, bool ranked)
    {
        var actor = Guid.NewGuid();
        var zeroChoices = omitted.Length == 0 && !ranked;
        var kind = ranked ? AssemblyVoteKind.RankedChoice : AssemblyVoteKind.YesNo;
        var majority = ranked || zeroChoices ? RequiredMajority.Simple : RequiredMajority.TwoThirds;
        var audience = zeroChoices ? IndicativeAudience.None : IndicativeAudience.AllMembers;
        var disclosure = zeroChoices ? BallotDisclosure.BoardOnly : BallotDisclosure.RosterSeesNames;
        var culture = zeroChoices ? "en" : "es";
        var baseline = new AssemblyVoteDraftFormViewModel
        {
            Title = new(StringComparer.Ordinal) { ["en"] = "Existing", ["es"] = "Anterior" },
            OfficialText = new(StringComparer.Ordinal) { ["en"] = "Motion", ["es"] = "Moción" },
            OfficialCulture = culture,
            Kind = kind,
            RequiredMajority = majority,
            IndicativeAudience = audience,
            BallotDisclosure = disclosure,
            ClosesAt = new LocalDateTime(2026, 9, 2, 15, 0),
            GeneralAssemblyId = _fx.AgendaId,
            Options = [new() { Key = "a", Label = new(StringComparer.Ordinal) { ["en"] = "A", ["es"] = "A" } },
                new() { Key = "b", Label = new(StringComparer.Ordinal) { ["en"] = "B", ["es"] = "B" } }],
        };
        var voteId = edit ? (await _fx.Service.CreateDraftAsync(baseline.ToDraft(FixedOrgTimeZone.Madrid.Zone), actor)).VoteId : null;
        if (edit) voteId.Should().NotBeNull();
        var registrations = new ServiceCollection().AddLogging();
        registrations.AddControllers(options => options.ModelBinderProviders.Insert(0, new LocalDateTimeModelBinderProvider()));
        using var services = registrations.BuildServiceProvider();
        var http = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.ToString())], "test")),
        };
        _fx.Users.GetUserInfoAsync(actor, Arg.Any<CancellationToken>())
            .Returns(UserInfo.Create(new User { Id = actor }, [], [], null));
        var controller = new GovernanceVotesAdminController(_fx.Users, _fx.Service, FixedOrgTimeZone.Madrid,
            Substitute.For<IStringLocalizer<GovernanceResource>>(), NullLogger<GovernanceVotesAdminController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, Substitute.For<ITempDataProvider>()),
            Url = Substitute.For<IUrlHelper>(),
        };
        var fields = new Dictionary<string, StringValues>(StringComparer.Ordinal)
        {
            ["Title[en]"] = "Changed",
            ["Title[es]"] = "Cambiada",
            ["OfficialText[en]"] = "Motion",
            ["OfficialText[es]"] = "Moción",
            ["OfficialCulture"] = culture,
            ["Kind"] = ((int)kind).ToString(CultureInfo.InvariantCulture),
            ["RequiredMajority"] = ((int)majority).ToString(CultureInfo.InvariantCulture),
            ["IndicativeAudience"] = ((int)audience).ToString(CultureInfo.InvariantCulture),
            ["BallotDisclosure"] = ((int)disclosure).ToString(CultureInfo.InvariantCulture),
            ["ClosesAt"] = "2026-09-02T15:00",
            ["GeneralAssemblyId"] = _fx.AgendaId.ToString(),
            ["Options[0].Key"] = "a",
            ["Options[0].Label[en]"] = "A",
            ["Options[0].Label[es]"] = "A",
            ["Options[1].Key"] = "b",
            ["Options[1].Label[en]"] = "B",
            ["Options[1].Label[es]"] = "B",
        };
        if (omitted.Length > 0) fields.Remove(omitted);
        var metadata = services.GetRequiredService<IModelMetadataProvider>().GetMetadataForType(typeof(AssemblyVoteDraftFormViewModel));
        var binder = services.GetRequiredService<IModelBinderFactory>().CreateBinder(new ModelBinderFactoryContext
        {
            Metadata = metadata,
            CacheToken = typeof(AssemblyVoteDraftFormViewModel),
        });
        var binding = DefaultModelBindingContext.CreateBindingContext(controller.ControllerContext,
            new FormValueProvider(BindingSource.Form, new FormCollection(fields), CultureInfo.InvariantCulture),
            metadata, bindingInfo: null, modelName: "");
        await binder.BindModelAsync(binding);
        var model = (AssemblyVoteDraftFormViewModel)binding.Result.Model!;
        services.GetRequiredService<IObjectModelValidator>().Validate(controller.ControllerContext, binding.ValidationState, "", model);
        model.Title.Should().ContainKey("en").WhoseValue.Should().Be("Changed");
        model.OfficialText.Should().ContainKey("es").WhoseValue.Should().Be("Moción");
        model.ClosesAt.Should().Be(new LocalDateTime(2026, 9, 2, 15, 0));
        if (omitted.Length == 0) controller.ModelState.IsValid.Should().BeTrue();
        _fx.Audit.ClearReceivedCalls();

        var result = edit ? await controller.Edit(voteId!.Value, model, null) : await controller.Create(model, null);

        var refused = omitted.Length > 0;
        if (refused)
        {
            result.Should().BeOfType<ViewResult>().Which.Model.Should().BeSameAs(model);
            controller.ModelState[omitted]!.Errors.Should().ContainSingle();
            _fx.Audit.ReceivedCalls().Should().BeEmpty();
        }
        else result.Should().BeOfType<RedirectToActionResult>();
        var votes = await _fx.Db.AssemblyVotes.AsNoTracking().ToListAsync();
        votes.Should().HaveCount(refused && !edit ? 0 : 1);
        if (votes.Count == 0) return;
        var stored = votes.Single();
        stored.Title.Resolve("en", stored.OfficialCulture).Should().Be(refused ? "Existing" : "Changed");
        stored.Kind.Should().Be(kind);
        stored.RequiredMajority.Should().Be(majority);
        stored.IndicativeAudience.Should().Be(audience);
        stored.BallotDisclosure.Should().Be(disclosure);
        stored.OfficialCulture.Should().Be(culture);
        (await _fx.Db.AssemblyVoteOptions.AsNoTracking().Where(o => o.VoteId == stored.Id).Select(o => o.Key).ToListAsync())
            .Should().BeEquivalentTo(ranked ? ["a", "b"] : []);
    }

    [HumansFact]
    public async Task UpdateDraftAsync_OnARankedDraft_ReplacesTheOptions()
    {
        var vote = await _fx.AddVoteAsync(
            status: AssemblyVoteStatus.Draft,
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1)]);

        var result = await _fx.Service.UpdateDraftAsync(
            vote.Id,
            _fx.DraftFor(vote, AssemblyVoteKind.RankedChoice, ["c", "d"]),
            Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.Ok);
        var keys = await _fx.Db.AssemblyVoteOptions
            .AsNoTracking()
            .Where(o => o.VoteId == vote.Id)
            .Select(o => o.Key)
            .ToListAsync();
        keys.Should().BeEquivalentTo(["c", "d"]);
    }

    [HumansFact]
    public async Task Read_AfterClosesAtPasses_StampsAnnouncedClosingTime()
    {
        var closesAt = _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5);
        var vote = await _fx.AddVoteAsync(closesAt: closesAt);

        // Nobody looks for 45 minutes. The acta must still say the vote closed when it said
        // it would, not when the sweep got round to it.
        _fx.Clock.AdvanceMinutes(50);

        await _fx.Service.GetVoteForMemberAsync(
            vote.Id, Guid.NewGuid());

        var stored = await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id);
        stored.ClosedAt.Should().Be(closesAt);
    }

    [HumansFact]
    public async Task StopAsync_StampsTheMomentTheAdminStopped()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(6));
        var adminId = Guid.NewGuid();

        var result = await _fx.Service.StopAsync(
            vote.Id, adminId);

        result.Should().Be(AssemblyVoteActionResult.Ok);
        var stored = await _fx.Db.AssemblyVotes
            .AsNoTracking()
            .FirstAsync(v => v.Id == vote.Id);
        stored.ClosedAt.Should().Be(_fx.Clock.GetCurrentInstant(),
            "an Admin stop really does close the vote now, unlike a lapse");
    }

    [HumansFact]
    public async Task StoredResult_RoundTripsItsComputedAtInstant()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5));
        var userId = Guid.NewGuid();
        var roster = await _fx.AddRosterRowAsync(vote.Id, userId, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, roster.Id, AssemblyBallotChoice.Yes);

        _fx.Clock.AdvanceMinutes(10);

        var results = await _fx.Service.GetResultsAsync(vote.Id);

        results!.Result.ComputedAt.Should().NotBe(Instant.MinValue,
            "an Instant needs NodaTime's converters — the default ones silently read back MinValue");
        results.Result.ComputedAt.Should().Be(_fx.Clock.GetCurrentInstant());
    }

    [HumansFact]
    public async Task CreateDraftAsync_OnARankedDraftWithAnUnlabelledOption_IsRejected()
    {
        var draft = new AssemblyVoteDraft(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["en"] = "Test vote" },
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["en"] = "Text" },
            "en",
            null,
            AssemblyVoteKind.RankedChoice,
            RequiredMajority.Simple,
            IndicativeAudience.None,
            BallotDisclosure.BoardOnly,
            null,
            _fx.Clock.GetCurrentInstant() + Duration.FromDays(1),
            [
                new AssemblyVoteDraftOption("a", 0,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["en"] = "Option A" }),
                new AssemblyVoteDraftOption("b", 1,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)),
            ]);

        var (voteId, _) = await _fx.Service.CreateDraftAsync(
            draft, Guid.NewGuid());

        voteId.Should().BeNull(
            "an option with a key but no label would open as a blank line on a binding ballot");
    }

    [HumansFact]
    public async Task ReassignAsync_AuditsEveryVoteTheMergedAccountWasRosteredOn()
    {
        var vote = await _fx.AddVoteAsync();
        var source = Guid.NewGuid();
        var target = Guid.NewGuid();
        var sourceRoster = await _fx.AddRosterRowAsync(vote.Id, source, isOfficial: true);
        await _fx.AddRosterRowAsync(vote.Id, target, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, sourceRoster.Id, AssemblyBallotChoice.Yes);

        var actor = Guid.NewGuid();
        await _fx.Service.ReassignAsync(
            source, target, actor, _fx.Clock.GetCurrentInstant(), CancellationToken.None);

        // The merge leaves the roster row and the ballot alone, so the visible record that
        // it found them is the audit entry — on the vote, which is the entity a Board member
        // can actually open.
        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyVoteRosterMerged,
            "AssemblyVote",
            vote.Id,
            Arg.Is<string>(d => d.Contains(source.ToString(), StringComparison.Ordinal)),
            actor,
            vote.Id,
            "AssemblyVote");
    }

    [HumansFact]
    public async Task PreFillTranslationsAsync_FillsBlanksAndLeavesAuthoredTextAlone()
    {
        var vote = await _fx.AddVoteAsync(
            status: AssemblyVoteStatus.Draft,
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1)]);

        // The author already wrote the Spanish title themselves; only the blanks may be filled.
        var tracked = await _fx.Db.AssemblyVotes.SingleAsync(
            v => v.Id == vote.Id);
        tracked.Title = new GovernanceLocalizedText(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = "Test vote",
            ["es"] = "Mi propio título",
        });
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();

        StubTranslation("es");

        var filled = await _fx.Service.PreFillTranslationsAsync(
            vote.Id, ["en", "es"], Guid.NewGuid());

        // Official text and the two option labels — the authored Spanish title is not one of them.
        filled.Should().Be(3);

        var stored = await _fx.Db.AssemblyVotes
            .Include(v => v.Options)
            .AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);

        stored.Title.Resolve("es", "en").Should().Be("Mi propio título",
            "a machine translation never overwrites what the Board wrote");
        stored.Title.Resolve("en", "en").Should().Be("Test vote");
        stored.OfficialText.Resolve("es", "en").Should().Be("ES:Text");
        stored.Options.Single(o => string.Equals(o.Key, "a", StringComparison.Ordinal))
            .Label.Resolve("es", "en").Should().Be("ES:a");
        stored.Options.Single(o => string.Equals(o.Key, "b", StringComparison.Ordinal))
            .Label.Resolve("es", "en").Should().Be("ES:b");
    }

    [HumansFact]
    public async Task PreFillTranslationsAsync_OnAnOpenVote_ChangesNothing()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Open);
        StubTranslation("es");

        var filled = await _fx.Service.PreFillTranslationsAsync(
            vote.Id, ["en", "es"], Guid.NewGuid());

        filled.Should().Be(0,
            "translating a motion the electorate is already voting on would change what some members read");
        await _fx.Translation.DidNotReceive().TranslateAsync(
            Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<string>(),
            Arg.Any<CancellationToken>());

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Title.HasCulture("es").Should().BeFalse();
    }

    [HumansFact]
    public async Task PreFillTranslationsAsync_WhenTheDraftIsEditedWhileTranslating_WritesNothing()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);

        // The Board rewrites the motion while the translator is waiting on Google. The draft
        // is still a draft, so only the revision it was read at can catch this.
        _fx.Translation.TranslateAsync(
                Arg.Any<IReadOnlyList<string>>(), "en", "es", Arg.Any<CancellationToken>())
            .Returns(async ci =>
            {
                var tracked = await _fx.Db.AssemblyVotes.SingleAsync(
                    v => v.Id == vote.Id);
                tracked.Title = new GovernanceLocalizedText(
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["en"] = "The motion the Board actually wants",
                    });
                tracked.UpdatedAt = _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(5);
                await _fx.Db.SaveChangesAsync();
                _fx.Db.ChangeTracker.Clear();

                return [.. ci.Arg<IReadOnlyList<string>>().Select(t => "ES:" + t)];
            });

        var filled = await _fx.Service.PreFillTranslationsAsync(
            vote.Id, ["en", "es"], Guid.NewGuid());

        filled.Should().Be(0, "nothing was stored, so nothing was filled");

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Title.Resolve("en", "en").Should().Be("The motion the Board actually wants",
            "the Board's own wording outranks a machine translation of the wording it replaced");
        stored.Title.HasCulture("es").Should().BeFalse();
    }

    /// <summary>Echoes each source string back prefixed, so a filled blank is recognisable.</summary>
    private void StubTranslation(string target)
    {
        var prefix = target.ToUpperInvariant() + ":";
        _fx.Translation.TranslateAsync(
                Arg.Any<IReadOnlyList<string>>(), "en", target, Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult<IReadOnlyList<string>>(
                [.. ci.Arg<IReadOnlyList<string>>().Select(t => prefix + t)]));
    }

    // Post-transition side effects are never allowed to undo the transition.

    [HumansFact]
    public async Task OpenAsync_Succeeds_EvenWhenRecipientLookupThrows()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var asociado = Guid.NewGuid();
        _fx.StubActiveUsers(asociado);
        _fx.Applications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([asociado]));

        // Resolving recipients happens after the vote is already persisted Open, and Open is
        // irreversible with no retry path.
        var infos = await _fx.Users.GetUserInfosAsync([asociado]);
        _fx.Users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => ResolveRecipientsAsync(call.Arg<CancellationToken>()));

        async ValueTask<IReadOnlyDictionary<Guid, UserInfo>> ResolveRecipientsAsync(CancellationToken ct)
        {
            var lookupVote = await _fx.Db.AssemblyVotes.AsNoTracking().SingleAsync(v => v.Id == vote.Id, ct);
            if (lookupVote.Status == AssemblyVoteStatus.Open)
                throw new InvalidOperationException("recipient lookup is down");
            return infos;
        }

        var (result, _) = await _fx.Service.OpenAsync(
            vote.Id, Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.Ok);

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Open,
            "the roster is snapshotted and the vote is open — a failed lookup cannot unwind that");
    }

    [HumansFact]
    public async Task CancelAsync_WithAnOverlongReason_IsRejected()
    {
        var vote = await _fx.AddVoteAsync();

        var result = await _fx.Service.CancelAsync(
            vote.Id, new string('x', 4001), Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.Invalid,
            "the column is varchar(4000) — an over-long reason is a rejection, not a 500");

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Open);
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelAsync_WithANearMaximumReason_PreservesTheFullAuditReason(bool splitPair)
    {
        var vote = await _fx.AddVoteAsync();
        var prefix = $"Cancelled assembly vote {vote.Id}: ";
        var reason = splitPair
            ? new string('x', 3998 - prefix.Length) + "😀" + new string('y', prefix.Length)
            : new string('x', 4000);
        var expectedDescription = prefix + reason;

        await _fx.Service.CancelAsync(
            vote.Id, reason, Guid.NewGuid());

        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyVoteCancelled, Arg.Any<string>(), Arg.Any<Guid>(),
            Arg.Is<string>(d => string.Equals(d, expectedDescription, StringComparison.Ordinal)), Arg.Any<Guid>(),
            Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task ReassignAsync_MovesTheVoteActorReferencesToTheSurvivingAccount()
    {
        var source = Guid.NewGuid();
        var target = Guid.NewGuid();
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);

        var tracked = await _fx.Db.AssemblyVotes.SingleAsync(
            v => v.Id == vote.Id);
        tracked.CreatedByUserId = source;
        tracked.OpenedByUserId = source;
        tracked.ClosedByUserId = source;
        _fx.Db.AssemblyVotePeeks.Add(new AssemblyVotePeek
        {
            Id = Guid.NewGuid(),
            VoteId = vote.Id,
            AdminUserId = source,
            PeekedAt = _fx.Clock.GetCurrentInstant(),
        });
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();

        await _fx.Service.ReassignAsync(
            source, target, Guid.NewGuid(), _fx.Clock.GetCurrentInstant(), CancellationToken.None);

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.ClosedByUserId.Should().Be(target,
            "the acta names the closer, and the source account is about to become a tombstone");
        stored.OpenedByUserId.Should().Be(target);
        stored.CreatedByUserId.Should().Be(target,
            "otherwise the author's GDPR export loses every vote they drafted");

        var peek = await _fx.Db.AssemblyVotePeeks.AsNoTracking()
            .SingleAsync(p => p.VoteId == vote.Id);
        peek.AdminUserId.Should().Be(target,
            "the peek list is published on the results page and must name the surviving human");
    }

    /// <summary>
    /// One actor column per vote, which is the shape a real merge meets: a motion is usually
    /// drafted by one admin, opened by another and stopped by a third. The test above puts the
    /// merged account in all three columns of one row, so it passes even if the query that
    /// selects the rows stops looking at one of the columns — that row still loads through
    /// another. Here each row has exactly one way in.
    /// </summary>
    [HumansFact]
    public async Task ReassignAsync_MovesEachActorColumn_WhenSoleActorOnVote()
    {
        var source = Guid.NewGuid();
        var target = Guid.NewGuid();
        var other = Guid.NewGuid();

        var drafted = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        var opened = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        var closed = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);

        var draftedRow = await _fx.Db.AssemblyVotes.SingleAsync(v => v.Id == drafted.Id);
        draftedRow.CreatedByUserId = source;
        draftedRow.OpenedByUserId = other;
        draftedRow.ClosedByUserId = other;

        var openedRow = await _fx.Db.AssemblyVotes.SingleAsync(v => v.Id == opened.Id);
        openedRow.CreatedByUserId = other;
        openedRow.OpenedByUserId = source;
        openedRow.ClosedByUserId = null;

        var closedRow = await _fx.Db.AssemblyVotes.SingleAsync(v => v.Id == closed.Id);
        closedRow.CreatedByUserId = other;
        closedRow.OpenedByUserId = null;
        closedRow.ClosedByUserId = source;

        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();

        await _fx.Service.ReassignAsync(
            source, target, Guid.NewGuid(), _fx.Clock.GetCurrentInstant(), CancellationToken.None);

        var storedDrafted = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == drafted.Id);
        storedDrafted.CreatedByUserId.Should().Be(target);
        storedDrafted.OpenedByUserId.Should().Be(other, "only the merged account's columns move");
        storedDrafted.ClosedByUserId.Should().Be(other);

        var storedOpened = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == opened.Id);
        storedOpened.OpenedByUserId.Should().Be(target);
        storedOpened.CreatedByUserId.Should().Be(other);
        storedOpened.ClosedByUserId.Should().BeNull();

        var storedClosed = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == closed.Id);
        storedClosed.ClosedByUserId.Should().Be(target,
            "otherwise the acta loses the closer's name on exactly the votes a real merge touches");
        storedClosed.CreatedByUserId.Should().Be(other);
        storedClosed.OpenedByUserId.Should().BeNull();
    }

    // A snapshot taken before somebody else's transition never undoes it.

    [HumansFact]
    public async Task UpdateAsync_WithASnapshotTakenBeforeTheVoteClosed_WritesNothing()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(6));

        // What an Admin's Cancel form would be holding: the vote as it was Open.
        var stale = await _fx.Repository.GetByIdAsync(
            vote.Id);
        _fx.Db.ChangeTracker.Clear();

        await _fx.Service.StopAsync(
            vote.Id, Guid.NewGuid());
        _fx.Db.ChangeTracker.Clear();

        var written = await _fx.Repository.UpdateAsync(
            stale!, AssemblyVoteStatus.Open);

        written.Should().BeFalse();
        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Closed,
            "a closed vote never reopens, whatever an earlier read was holding");
        stored.ResultJson.Should().NotBeNull("and its stored tally is not blanked either");
    }

    [HumansFact]
    public async Task ReplaceOptionsAsync_DraftReadBeforeOpen_WritesNothing()
    {
        var vote = await _fx.AddVoteAsync(
            status: AssemblyVoteStatus.Draft,
            kind: AssemblyVoteKind.RankedChoice,
            options: [("a", 0), ("b", 1)]);

        var asociado = Guid.NewGuid();
        _fx.StubActiveUsers(asociado);
        _fx.Applications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([asociado]));

        var stale = await _fx.Repository.GetByIdAsync(
            vote.Id);
        _fx.Db.ChangeTracker.Clear();

        var (opened, _) = await _fx.Service.OpenAsync(
            vote.Id, Guid.NewGuid());
        opened.Should().Be(AssemblyVoteActionResult.Ok);
        _fx.Db.ChangeTracker.Clear();

        var written = await _fx.Repository.ReplaceOptionsAsync(
            stale!,
            [new AssemblyVoteOption
            {
                Id = Guid.NewGuid(),
                VoteId = vote.Id,
                Key = "c",
                Order = 0,
                Label = new GovernanceLocalizedText(
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["en"] = "C" }),
            }]);

        written.Should().BeFalse();
        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Open, "an edit never un-opens a vote");
        var keys = await _fx.Db.AssemblyVoteOptions.AsNoTracking()
            .Where(o => o.VoteId == vote.Id)
            .Select(o => o.Key)
            .ToListAsync();
        keys.Should().BeEquivalentTo(["a", "b"],
            "the electorate is already reading these options");
    }

    [HumansFact]
    public async Task DeleteAsync_VoteOpenedSinceRead_DeletesNothing()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var asociado = Guid.NewGuid();
        _fx.StubActiveUsers(asociado);
        _fx.Applications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([asociado]));

        var (opened, _) = await _fx.Service.OpenAsync(
            vote.Id, Guid.NewGuid());
        opened.Should().Be(AssemblyVoteActionResult.Ok);
        _fx.Db.ChangeTracker.Clear();

        var deleted = await _fx.Repository.DeleteAsync(
            vote.Id);

        deleted.Should().BeFalse();
        (await _fx.Db.AssemblyVotes.AsNoTracking()
            .AnyAsync(v => v.Id == vote.Id))
            .Should().BeTrue("the roster is frozen and the electorate has been told to vote");
    }

    [HumansFact]
    public async Task OpenWithRosterAsync_OpenedByOther_WritesNoSecondRoster()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Draft);
        var asociado = Guid.NewGuid();
        _fx.StubActiveUsers(asociado);
        _fx.Applications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([asociado]));

        var (opened, _) = await _fx.Service.OpenAsync(
            vote.Id, Guid.NewGuid());
        opened.Should().Be(AssemblyVoteActionResult.Ok);
        _fx.Db.ChangeTracker.Clear();

        // A second Open that was building its roster while the first one committed.
        var stored = await _fx.Repository.GetByIdAsync(
            vote.Id);
        _fx.Db.ChangeTracker.Clear();

        var written = await _fx.Repository.OpenWithRosterAsync(
            stored!,
            [new AssemblyVoteRoster
            {
                Id = Guid.NewGuid(),
                VoteId = vote.Id,
                UserId = Guid.NewGuid(),
                IsOfficial = true,
            }]);

        written.Should().BeFalse();
        var roster = await _fx.Db.AssemblyVoteRosterEntries.AsNoTracking()
            .Where(r => r.VoteId == vote.Id)
            .ToListAsync();
        roster.Should().ContainSingle("the roster is written exactly once, at the open that won")
            .Which.UserId.Should().Be(asociado);
    }

    [HumansTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Assembly_Sweep_KeepsDeliveryFailureWhenLaterPhaseFails(bool shutdownRequested)
    {
        using var shutdown = new CancellationTokenSource();
        var repo = Substitute.For<IAssemblyVoteRepository>();
        var now = _fx.Clock.GetCurrentInstant();
        var earlier = new IOException("Reminder discovery failed");
        Exception later = shutdownRequested ? new OperationCanceledException(shutdown.Token) : new IOException("Lapse discovery failed");
        repo.GetAssembliesAsync(shutdown.Token)
            .Returns(Task.FromException<IReadOnlyList<GeneralAssembly>>(earlier));
        repo.GetLapsedOpenVotesAsync(now, shutdown.Token).Returns(async Task<IReadOnlyList<AssemblyVote>> (_) =>
        { if (shutdownRequested) await shutdown.CancelAsync(); throw later; });
        var service = new AssemblyVoteService(repo, _fx.Applications, _fx.SystemRoles, _fx.Teams, _fx.Users,
            _fx.Email, _fx.Messages, _fx.Notifications, _fx.NotificationResolve, _fx.Audit, _fx.Translation, _fx.Clock, FixedOrgTimeZone.Madrid,
            NullLogger<AssemblyVoteService>.Instance);

        var action = () => service.RunSweepAsync(shutdown.Token);
        (await action.Should().ThrowAsync<AggregateException>()).Which.InnerExceptions.Should().Equal(earlier, later);
    }

    [HumansFact]
    public async Task OpenAsync_DeadlinePassesDuringRosterBuild_IsRejected()
    {
        var vote = await _fx.AddVoteAsync(
            status: AssemblyVoteStatus.Draft,
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(2));
        var asociado = Guid.NewGuid();
        _fx.StubActiveUsers(asociado);

        // Building the roster reads three other sections; here that takes long enough for the
        // announced deadline to pass.
        _fx.Applications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                _fx.Clock.AdvanceMinutes(5);
                return Task.FromResult<IReadOnlyList<Guid>>([asociado]);
            });

        var (result, _) = await _fx.Service.OpenAsync(
            vote.Id, Guid.NewGuid());

        result.Should().Be(AssemblyVoteActionResult.Invalid,
            "a vote that opens already lapsed gives its electorate no chance to vote");

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Draft);
        await _fx.Email.DidNotReceive()
            .SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpeningAlert_RoutesMergedRosterRowsToOneLiveRecipient(bool lookupFails)
    {
        var vote = await _fx.AddVoteAsync();
        var source = Guid.NewGuid();
        var survivor = Guid.NewGuid();
        var sourceRow = await _fx.AddRosterRowAsync(vote.Id, source, isOfficial: true, notified: false);
        var survivorRow = await _fx.AddRosterRowAsync(vote.Id, survivor, isOfficial: false, notified: false);
        _fx.StubMergedInto(source, survivor);
        if (lookupFails)
            _fx.Users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
                .Returns(ValueTask.FromException<IReadOnlyDictionary<Guid, UserInfo>>(new IOException("Identity lookup unavailable")));
        var effects = new AssemblyVoteService(_fx.Repository, _fx.Applications, _fx.SystemRoles, _fx.Teams, _fx.Users,
            _fx.Email, _fx.Messages, _fx.Notifications, _fx.NotificationResolve, _fx.Audit, _fx.Translation, _fx.Clock, FixedOrgTimeZone.Madrid,
            NullLogger<AssemblyVoteService>.Instance);

        await effects.AfterTransitionAsync("opening notices", vote.Id,
            token => effects.EmitOpenedAlertAsync(vote, [sourceRow, survivorRow], token));

        var notice = _fx.Notifications.ReceivedCalls().Should().ContainSingle().Subject.GetArguments();
        notice[0].Should().Be(GovernanceNotificationSources.AssemblyVoteOpened);
        var recipients = (IReadOnlyList<Guid>)notice[4]!;
        if (lookupFails) recipients.Should().BeEquivalentTo([source, survivor]);
        else recipients.Should().ContainSingle().Which.Should().Be(survivor);
    }

    [HumansFact]
    public async Task PeekAsync_AfterTheDeadlineHasPassed_RecordsNoPeek()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(30));
        var voter = Guid.NewGuid();
        _fx.StubActiveUsers(voter);
        var roster = await _fx.AddRosterRowAsync(vote.Id, voter, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, roster.Id, AssemblyBallotChoice.Yes);

        // Past the announced deadline the vote is closed for ballots and for the embargo, so
        // this is an ordinary results read. Recording it would accuse the Admin, on the
        // published peek list, of a look they did not take early.
        _fx.Clock.AdvanceHours(1);

        var (_, _, recorded) = await _fx.Service.PeekAsync(
            vote.Id, Guid.NewGuid());

        recorded.Should().BeFalse();
        var peeks = await _fx.Db.AssemblyVotePeeks.AsNoTracking()
            .Where(p => p.VoteId == vote.Id)
            .ToListAsync();
        peeks.Should().BeEmpty();
    }

    [HumansFact]
    public async Task OpenAsync_WhenTheDeadlinePassesRightAfterTheAlert_ResolvesIt()
    {
        var vote = await _fx.AddVoteAsync(
            status: AssemblyVoteStatus.Draft,
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(2));
        var member = Guid.NewGuid();
        _fx.StubActiveUsers(member);
        _fx.Applications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([member]));

        // Opening a vote that closes in two hours is allowed, and nothing settles a lapsed
        // vote until the hourly sweep runs — so the status alone still says Open.
        _fx.Notifications.When(n => n.SendAsync(
                Arg.Any<NotificationSourceDefinition>(), Arg.Any<NotificationClass>(),
                Arg.Any<NotificationPriority>(), Arg.Any<string>(),
                Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<string?>(), Arg.Any<string?>(),
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(),
                Arg.Any<CancellationToken>()))
            .Do(_ => _fx.Clock.AdvanceHours(3));

        (await _fx.Service.OpenAsync(
                vote.Id, Guid.NewGuid())).Result
            .Should().Be(AssemblyVoteActionResult.Ok);

        await _fx.NotificationResolve.Received().ResolveBySourceKeyAsync(
            GovernanceNotificationSources.AssemblyVoteOpened, vote.Id.ToString(), null,
            Arg.Any<CancellationToken>());
    }



    [HumansFact]
    public async Task CastBallotAsync_MergedAwayRowVoted_AmendsThatBallot()
    {
        var vote = await _fx.AddVoteAsync();
        var mergedAway = Guid.NewGuid();
        var survivor = Guid.NewGuid();
        _fx.StubMergedInto(mergedAway, survivor);
        var votedRow = await _fx.AddRosterRowAsync(vote.Id, mergedAway, isOfficial: true);
        var blankRow = await _fx.AddRosterRowAsync(vote.Id, survivor, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, votedRow.Id, AssemblyBallotChoice.Yes);

        (await _fx.Service.CastBallotAsync(vote.Id, survivor, AssemblyBallotChoice.No, null)).Should().Be(BallotSubmissionOutcome.Recorded);
        await _fx.Audit.Received(1).LogAsync(GovernanceAuditActions.AssemblyBallotChanged,
            Arg.Any<string>(), vote.Id, Arg.Any<string>(), survivor, Arg.Any<Guid?>(), Arg.Any<string?>());
        await _fx.NotificationResolve.Received(1).ResolveBySourceAsync(survivor,
            GovernanceNotificationSources.AssemblyVoteOpened, CancellationToken.None, vote.Id.ToString());

        // One human holding two rows on one vote is the merge's recorded defect. Resolving
        // them to the blank row would let this member cast a second ballot into a binding
        // tally; the row that already voted wins, so this is an amendment.
        var ballots = await _fx.Db.AssemblyBallots
            .Where(b => b.VoteId == vote.Id)
            .ToListAsync();
        ballots.Should().HaveCount(1);
        ballots[0].RosterId.Should().Be(votedRow.Id);
        ballots[0].Choice.Should().Be(AssemblyBallotChoice.No);
        blankRow.Id.Should().NotBe(votedRow.Id);
    }

    [HumansFact]
    public async Task CastBallotAsync_OnTheMergedAwayAccountsRosterRow_IsAccepted()
    {
        var vote = await _fx.AddVoteAsync();
        var mergedAway = Guid.NewGuid();
        var survivor = Guid.NewGuid();
        _fx.StubMergedInto(mergedAway, survivor);
        var row = await _fx.AddRosterRowAsync(vote.Id, mergedAway, isOfficial: true);

        var outcome = await _fx.Service.CastBallotAsync(
            vote.Id, survivor, AssemblyBallotChoice.Yes, null);

        // The merge leaves the roster row on the merged-away id, so the entitlement is only
        // reachable by walking the chain. Without that, the human who merged their accounts
        // is silently off the electorate of a vote they were enrolled in.
        outcome.Should().Be(BallotSubmissionOutcome.Recorded);
        var ballots = await _fx.Db.AssemblyBallots.AsNoTracking()
            .Where(b => b.VoteId == vote.Id)
            .ToListAsync();
        ballots.Should().ContainSingle().Which.RosterId.Should().Be(row.Id);
    }

    [HumansFact]
    public async Task GetVoteForMemberAsync_MergeSurvivor_ShowsThemOnRoster()
    {
        var vote = await _fx.AddVoteAsync();
        var mergedAway = Guid.NewGuid();
        var survivor = Guid.NewGuid();
        _fx.StubMergedInto(mergedAway, survivor);
        await _fx.AddRosterRowAsync(vote.Id, mergedAway, isOfficial: true);

        var detail = await _fx.Service.GetVoteForMemberAsync(
            vote.Id, survivor);

        detail!.IsOnRoster.Should().BeTrue(
            "off-roster would hide the ballot form from a member the frozen roster entitled");
        detail.IsOfficial.Should().BeTrue();
    }

    [HumansFact]
    public async Task ContributeForUserAsync_IncludesTheMergedAwayAccountsBallot()
    {
        var vote = await _fx.AddVoteAsync();
        var mergedAway = Guid.NewGuid();
        var survivor = Guid.NewGuid();
        _fx.StubMergedInto(mergedAway, survivor);
        var row = await _fx.AddRosterRowAsync(vote.Id, mergedAway, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, row.Id, AssemblyBallotChoice.No);

        var slices = await _fx.Service.ContributeForUserAsync(
            survivor, CancellationToken.None);

        // Erasure already follows the merge chain, so an export that does not is the same
        // data reachable for deletion but invisible to the subject who asked for it.
        var json = System.Text.Json.JsonSerializer.Serialize(
            slices.Single(x => string.Equals(
                x.SectionName, AssemblyVoteService.AssemblyVotes, StringComparison.Ordinal)).Data);
        json.Should().Contain("\"Choice\":");
    }

    [HumansFact]
    public async Task ContributeForUserAsync_MergedAwayId_StillReturnsTheirVotes()
    {
        var mergedAway = Guid.NewGuid();
        var survivor = Guid.NewGuid();
        _fx.StubMergedInto(mergedAway, survivor);
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);

        var tracked = await _fx.Db.AssemblyVotes.SingleAsync(
            v => v.Id == vote.Id);
        tracked.OpenedByUserId = survivor;
        tracked.ClosedByUserId = survivor;
        await _fx.Db.SaveChangesAsync();

        var slices = await _fx.Service.ContributeForUserAsync(
            mergedAway, CancellationToken.None);

        // The mirror image of the ballot slice: ReassignAsync moves the actor columns onto the
        // survivor, so the archived id owns none and the raw id returns an empty slice. The
        // roster read walks the chain, this one resolves forward — asking with either id has
        // to reach the same officer's record.
        var json = System.Text.Json.JsonSerializer.Serialize(
            slices.Single(x => string.Equals(
                x.SectionName, AssemblyVoteService.AssemblyVoteActions, StringComparison.Ordinal)).Data);
        json.Should().Contain("Opened").And.Contain("Closed");
    }

    [HumansTheory]
    [InlineData("es", "es")]
    [InlineData("", "en")]
    [InlineData(" ", "en")]
    [InlineData("not a culture!", "en")]
    [InlineData("fr-FR", "en")]
    public async Task AssemblyEmails_UseSupportedRecipientLanguage(string language, string expectedCulture)
    {
        using var actorCulture = new CultureScope("fr");
        var member = Guid.NewGuid();
        _fx.StubActiveUsers(member);
        var info = (await _fx.Users.GetUserInfosAsync([member]))[member]
            with
        { PreferredLanguage = language, };
        _fx.Users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IReadOnlyDictionary<Guid, UserInfo>>(
                new Dictionary<Guid, UserInfo> { [member] = info }));
        var vote = await _fx.AddVoteAsync();
        await _fx.AddRosterRowAsync(vote.Id, member, isOfficial: true);

        (await _fx.Service.CancelAsync(vote.Id, "Cancelled by admin", Guid.NewGuid()))
            .Should().Be(AssemblyVoteActionResult.Ok);

        await _fx.Email.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m => m.TemplateName == "assembly_vote_cancelled"
                && m.RecipientEmail == member + "@example.org"
                && m.Subject.EndsWith($"#{expectedCulture}", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task AssemblyEmails_TombstoneRecipient_SkipsDelivery()
    {
        var member = Guid.NewGuid();
        _fx.StubActiveUsers(member);
        var info = (await _fx.Users.GetUserInfosAsync([member]))[member] with { State = UserState.Deleted };
        var vote = await _fx.AddVoteAsync();
        var row = await _fx.AddRosterRowAsync(vote.Id, member, isOfficial: true);
        _fx.Users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, UserInfo> { [member] = info });

        (await _fx.Service.CancelAsync(vote.Id, "Cancelled by admin", Guid.NewGuid()))
            .Should().Be(AssemblyVoteActionResult.Ok);

        _fx.Email.ReceivedCalls().Should().BeEmpty();
        var stored = await _fx.Db.AssemblyVoteRosterEntries.AsNoTracking().SingleAsync(r => r.Id == row.Id);
        stored.UserId.Should().Be(member);
        stored.NotifiedAt.Should().Be(row.NotifiedAt);
        stored.ReminderSentAt.Should().BeNull();
    }

    [HumansFact]
    public async Task ReassignAsync_BothAccountsVoted_KeepsBothBallots()
    {
        var vote = await _fx.AddVoteAsync(status: AssemblyVoteStatus.Closed);
        var source = Guid.NewGuid();
        var target = Guid.NewGuid();
        _fx.StubActiveUsers(source, target);
        var sourceRow = await _fx.AddRosterRowAsync(vote.Id, source, isOfficial: true);
        var targetRow = await _fx.AddRosterRowAsync(vote.Id, target, isOfficial: true);
        await _fx.AddBallotAsync(vote.Id, sourceRow.Id, AssemblyBallotChoice.Yes);
        await _fx.AddBallotAsync(vote.Id, targetRow.Id, AssemblyBallotChoice.No);

        await _fx.Service.ReassignAsync(
            source, target, Guid.NewGuid(), _fx.Clock.GetCurrentInstant(), CancellationToken.None);

        // One human enrolled twice and voting twice is a defect in the vote itself. The
        // merge must not re-point or collapse either row: doing so destroys the only record
        // that the double vote happened. The merge chain resolves the survivor to the
        // merged-away id, so nothing becomes unreachable.
        var rows = await _fx.Db.AssemblyVoteRosterEntries.AsNoTracking()
            .Where(r => r.VoteId == vote.Id)
            .ToListAsync();
        rows.Select(r => r.UserId).Should().BeEquivalentTo([source, target],
            "the roster records who was entitled when the vote opened, not who holds the "
            + "account today");

        var ballots = await _fx.Db.AssemblyBallots.AsNoTracking()
            .Where(b => b.VoteId == vote.Id)
            .ToListAsync();
        ballots.Select(b => b.RosterId).Should().BeEquivalentTo([sourceRow.Id, targetRow.Id],
            "both ballots stay where they were cast");
    }


    [HumansFact]
    public async Task StopAsync_AlreadyStoppedByAnotherAdmin_ChangesNothing()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(6));
        var first = Guid.NewGuid();

        // Both admins read the vote as Open; the first one's stop commits.
        var second = await _fx.Repository.GetByIdAsync(
            vote.Id);
        _fx.Db.ChangeTracker.Clear();

        (await _fx.Service.StopAsync(vote.Id, first))
            .Should().Be(AssemblyVoteActionResult.Ok);
        _fx.Db.ChangeTracker.Clear();

        // The second request's write, built from that same Open read.
        second!.Status = AssemblyVoteStatus.Closed;
        second.ClosedAt = _fx.Clock.GetCurrentInstant() + Duration.FromMinutes(1);
        second.ClosedByUserId = Guid.NewGuid();

        var written = await _fx.Repository.UpdateAsync(
            second, AssemblyVoteStatus.Open);

        written.Should().BeFalse("the row is Closed, not the Open this write read");
        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.ClosedByUserId.Should().Be(first, "the acta names whoever's close actually landed");
        stored.ResultJson.Should().NotBeNull();
    }

    [HumansFact]
    public async Task OpenWithRosterAsync_WithARosterBuiltBeforeADraftEdit_WritesNothing()
    {
        var vote = await _fx.AddVoteAsync(
            status: AssemblyVoteStatus.Draft, kind: AssemblyVoteKind.YesNo);

        var stale = await _fx.Repository.GetByIdAsync(
            vote.Id);
        _fx.Db.ChangeTracker.Clear();

        // A Board edit lands while the roster is being built from that read.
        _fx.Clock.AdvanceMinutes(1);
        (await _fx.Service.UpdateDraftAsync(
                vote.Id,
                _fx.DraftFor(vote, AssemblyVoteKind.YesNo, []),
                Guid.NewGuid()))
            .Should().Be(AssemblyVoteActionResult.Ok);
        _fx.Db.ChangeTracker.Clear();

        stale!.Status = AssemblyVoteStatus.Open;
        stale.OpenedAt = _fx.Clock.GetCurrentInstant();
        stale.OpenedByUserId = Guid.NewGuid();

        var written = await _fx.Repository.OpenWithRosterAsync(
            stale,
            [new AssemblyVoteRoster
            {
                Id = Guid.NewGuid(),
                VoteId = vote.Id,
                UserId = Guid.NewGuid(),
                IsOfficial = true,
            }]);

        written.Should().BeFalse();
        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.Status.Should().Be(AssemblyVoteStatus.Draft,
            "the electorate would have been computed from content the vote no longer has");
        (await _fx.Db.AssemblyVoteRosterEntries.AsNoTracking()
            .AnyAsync(r => r.VoteId == vote.Id))
            .Should().BeFalse();
    }

    [HumansFact]
    public async Task GetVotesForMemberAsync_FinishesACloseThatNeverStoredItsResult()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(2));

        // A close that got its status down and then died: no result, no audit entry.
        var closing = await _fx.Db.AssemblyVotes
            .SingleAsync(v => v.Id == vote.Id);
        closing.Status = AssemblyVoteStatus.Closed;
        closing.ClosedAt = closing.ClosesAt;
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();
        _fx.Clock.AdvanceMinutes(10);

        // A list read, not a read of that vote's own page.
        await _fx.Service.GetVotesForMemberAsync(
            Guid.NewGuid());

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.ResultJson.Should().NotBeNull(
            "an interrupted close must not wait for somebody to open that one vote");
        await _fx.Audit.Received(1).LogAsync(
            GovernanceAuditActions.AssemblyVoteClosed, GovernanceAuditSubjectTypes.AssemblyVote, vote.Id,
            Arg.Any<string>(), AssemblyVoteService.LapseJobName);
    }

    [HumansFact]
    public async Task RunLapseAndReminderSweepAsync_FinishesACloseThatNeverStoredItsResult()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(2));

        var closing = await _fx.Db.AssemblyVotes
            .SingleAsync(v => v.Id == vote.Id);
        closing.Status = AssemblyVoteStatus.Closed;
        closing.ClosedAt = closing.ClosesAt;
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();
        _fx.Clock.AdvanceMinutes(10);

        await _fx.Service.RunSweepAsync();

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.ResultJson.Should().NotBeNull(
            "the sweep queries Open votes, and this one is Closed with its tally still owed");
    }

    [HumansFact]
    public async Task Read_WhileACloseIsStillFinishing_DoesNotReplayIt()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(2));

        // A close whose status write has just committed: its own tail — the audit entry, the
        // notification, the tally — is running in another request right now.
        var closing = await _fx.Db.AssemblyVotes
            .SingleAsync(v => v.Id == vote.Id);
        closing.Status = AssemblyVoteStatus.Closed;
        closing.ClosedAt = closing.ClosesAt;
        closing.UpdatedAt = _fx.Clock.GetCurrentInstant();
        await _fx.Db.SaveChangesAsync();
        _fx.Db.ChangeTracker.Clear();

        await _fx.Service.GetVotesForMemberAsync(
            Guid.NewGuid());

        var stored = await _fx.Db.AssemblyVotes.AsNoTracking()
            .SingleAsync(v => v.Id == vote.Id);
        stored.ResultJson.Should().BeNull(
            "the close is running, not interrupted; the request that owns it stores the tally");
        await _fx.Audit.DidNotReceive().LogAsync(
            GovernanceAuditActions.AssemblyVoteClosed, GovernanceAuditSubjectTypes.AssemblyVote, vote.Id,
            Arg.Any<string>(), Arg.Any<string>());
    }

    [HumansFact]
    public async Task PeekAsync_VoteClosedMidRequest_RecordsNoPeek()
    {
        var vote = await _fx.AddVoteAsync(
            closesAt: _fx.Clock.GetCurrentInstant() + Duration.FromHours(6));

        // Straight at the repository: the service settles first, so the only way to reach the
        // peek write on a closed row is the race this guards.
        (await _fx.Service.StopAsync(
                vote.Id, Guid.NewGuid()))
            .Should().Be(AssemblyVoteActionResult.Ok);
        _fx.Db.ChangeTracker.Clear();

        var recorded = await _fx.Repository.AddPeekAsync(
            new AssemblyVotePeek
            {
                Id = Guid.NewGuid(),
                VoteId = vote.Id,
                AdminUserId = Guid.NewGuid(),
                PeekedAt = _fx.Clock.GetCurrentInstant(),
            });

        recorded.Should().BeFalse();
        (await _fx.Db.AssemblyVotePeeks.AsNoTracking()
            .AnyAsync(p => p.VoteId == vote.Id))
            .Should().BeFalse("the results page publishes peeks, and nobody looked early");
    }
}
