using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Consent.Contracts;
using Humans.Email.Contracts;
using Humans.Gdpr.Contracts;
using Humans.Teams.Contracts;
using Humans.Tickets.Contracts;
using Humans.Users.Contracts;
using Humans.Users.Data;
using Humans.Users.Data.Repositories;
using Humans.Users.Services;
using Humans.Users.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NSubstitute;

namespace Humans.Users.Tests.Services;

public sealed class UnfinishedSignupServiceTests : ServiceTestHarness
{
    private const string First = "signup_reminder_first";
    private const string Second = "signup_reminder_second";
    private const string Final = "signup_final_warning";
    private const string Deletion = "unfinished_signup_deletion";

    private static readonly Instant Day0 = Instant.FromUtc(2026, 3, 1, 12, 0);

    private readonly Dictionary<Guid, UserInfo> _people = [];
    private readonly HashSet<Guid> _signed = [];
    private readonly Dictionary<Guid, ConsentReviewInfo> _reviews = [];
    private readonly List<(int Day, Guid UserId, string Template)> _sent = [];
    private readonly IUserManagement _users = Substitute.For<IUserManagement>();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly FakeCurrentUserContext _caller = new();
    private readonly UserRepository _repo;
    private readonly UnfinishedSignupService _service;

    public UnfinishedSignupServiceTests() : base(Day0)
    {
        _repo = new UserRepository(DbFactory, Clock);
        _users.GetAllUserInfosAsync(Arg.Any<CancellationToken>()).Returns(_ => [.. _people.Values]);
        _users.GetRawUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => _people.GetValueOrDefault(call.Arg<Guid>()));
        _users.SetDeletionPendingAsync(Arg.Any<Guid>(), Arg.Any<Instant>(), Arg.Any<Instant>(),
                Arg.Any<Instant?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var id = call.ArgAt<Guid>(0);
                _people[id] = _people[id] with
                {
                    State = UserState.DeletePending,
                    DeletionRequestedAt = call.ArgAt<Instant>(1),
                };
                return true;
            });
        _email.When(e => e.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>()))
            .Do(call => _sent.Add((Today, call.Arg<EmailMessage>().UserId!.Value, call.Arg<EmailMessage>().TemplateName)));

        var consents = Substitute.For<IConsentService>();
        consents.GetConsentedUsersForTeamAsync(Arg.Any<IEnumerable<Guid>>(), SystemTeamIds.Volunteers, Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<IEnumerable<Guid>>().Where(_signed.Contains).ToHashSet());
        consents.GetConsentReviewsAsync(Arg.Any<CancellationToken>()).Returns(_reviews);
        var tickets = Substitute.For<ITicketService>();
        tickets.GetUserTicketHoldingsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new UserTicketHoldings(0, []));
        var emails = Substitute.For<IUserEmailService>();
        emails.GetNotificationTargetEmailsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string>());

        var messages = TestUsersEmails.Create();
        var caller = TestUsersCaller.Create(_caller);
        _service = new UnfinishedSignupService(_repo, _users, consents,
            new AccountDeletionService(_users, emails, Substitute.For<ITeamWrite>(), Substitute.For<ISystemRoleWrite>(),
                Substitute.For<IGdprService>(), tickets, Substitute.For<IUserInfoSliceRefresher>(), AuditLog, _email,
                messages, Clock, Substitute.For<IHostEnvironment>(), caller, NullLogger<AccountDeletionService>.Instance),
            _email, messages, caller, AuditLog, Clock, NullLogger<UnfinishedSignupService>.Instance);
    }

    private int Today => (int)(Clock.GetCurrentInstant() - Day0).TotalDays;

    [HumansTheory]
    [Xunit.InlineData(UserState.Bare)]
    [Xunit.InlineData(UserState.Active)]
    public async Task FollowUp_Unfinished_WarnsThenRequestsDeletion(UserState state)
    {
        var id = Add(state);

        await RunDailyAsync(days: 100);

        _sent.Should().Equal((7, id, First), (30, id, Second), (55, id, Final), (60, id, Deletion));
        _people[id].DeletionRequestedAt.Should().Be(Day0 + Duration.FromDays(60));
        await AuditLog.Received(3).LogAsync(UsersAuditActions.SignupReminderSent, AuditSubjectTypes.User, id,
            Arg.Any<string>(), "FollowUpUnfinishedSignupsJob", Arg.Any<Guid?>(), Arg.Any<string?>());
        await AuditLog.Received(1).LogAsync(UsersAuditActions.UnfinishedSignupDeletionRequested, AuditSubjectTypes.User, id,
            Arg.Any<string>(), "FollowUpUnfinishedSignupsJob", Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task FollowUp_OldAccount_GetsEveryWarningFirst()
    {
        var id = Add(UserState.Bare, signedIn: Day0 - Duration.FromDays(400));

        await RunDailyAsync(days: 60);

        _sent.Should().Equal((0, id, First), (23, id, Second), (48, id, Final), (53, id, Deletion));
    }

    [HumansFact]
    public async Task FollowUp_SignInAfterWarning_StartsOver()
    {
        var id = Add(UserState.Bare);
        await RunDailyAsync(days: 57);
        _people[id] = _people[id] with { LastSignInAt = Clock.GetCurrentInstant() };
        _sent.Clear();

        await RunDailyAsync(days: 40);

        _sent.Should().Equal((58 + 7, id, First), (58 + 30, id, Second));
    }

    [HumansFact]
    public async Task FollowUp_CancelledDeletion_StartsOver()
    {
        var id = Add(UserState.Bare);
        Db.Users.Add(new User { Id = id, State = UserState.DeletePending });
        await Db.SaveChangesAsync();
        await RunDailyAsync(days: 60);
        await _repo.ClearDeletionAsync(id);
        _people[id] = _people[id] with { State = UserState.Bare, DeletionRequestedAt = null };
        _sent.Clear();

        await _service.FollowUpAsync();

        _sent.Should().Equal((Today, id, First));
    }

    [HumansTheory]
    [Xunit.InlineData(ContactSource.Manual)]
    [Xunit.InlineData(ContactSource.MailerLite)]
    [Xunit.InlineData(ContactSource.TicketTailor)]
    public async Task FollowUp_ImportedContact_IsLeftAlone(ContactSource source)
    {
        var id = Add(UserState.Bare);
        _people[id] = _people[id] with { ContactSource = source };

        await RunDailyAsync(days: 100);

        _sent.Should().BeEmpty();
    }

    [HumansFact]
    public async Task FollowUp_FakeAccount_IsLeftAlone()
    {
        var id = Add(UserState.Bare);
        _people[id] = _people[id] with { IsFake = true };

        await RunDailyAsync(days: 100);

        _sent.Should().BeEmpty();
    }

    [HumansFact]
    public async Task FollowUp_NoVerifiedEmail_IsLeftAlone()
    {
        var id = Add(UserState.Bare);
        _people[id] = _people[id] with { UserEmails = [] };

        await RunDailyAsync(days: 100);

        _sent.Should().BeEmpty();
        _people[id].DeletionRequestedAt.Should().BeNull();
    }

    [HumansFact]
    public async Task FollowUp_NoRecordedSignIn_IsLeftAlone()
    {
        var id = Add(UserState.Bare);
        _people[id] = _people[id] with { LastSignInAt = null };

        await RunDailyAsync(days: 100);

        _sent.Should().BeEmpty();
    }

    [HumansTheory]
    [Xunit.InlineData(UserState.DeletePending)]
    [Xunit.InlineData(UserState.Suspended)]
    [Xunit.InlineData(UserState.AdminSuspended)]
    [Xunit.InlineData(UserState.Rejected)]
    [Xunit.InlineData(UserState.Deleted)]
    [Xunit.InlineData(UserState.Merged)]
    public async Task FollowUp_OtherState_IsLeftAlone(UserState state)
    {
        Add(state);

        await RunDailyAsync(days: 100);

        _sent.Should().BeEmpty();
    }

    [HumansFact]
    public async Task FollowUp_FinishedSignup_IsLeftAlone()
    {
        _signed.Add(Add(UserState.Active));

        await RunDailyAsync(days: 100);

        _sent.Should().BeEmpty();
    }

    [HumansTheory]
    [Xunit.InlineData(ConsentCheckStatus.Pending, false)]
    [Xunit.InlineData(ConsentCheckStatus.Flagged, false)]
    [Xunit.InlineData(null, true)]
    public async Task FollowUp_FinishedBeforeNewDocument_IsLeftAlone(ConsentCheckStatus? status, bool approved)
    {
        var id = Add(UserState.Active);
        _reviews[id] = ConsentReviewInfo.None() with { Status = status, IsApproved = approved };

        await RunDailyAsync(days: 100);

        _sent.Should().BeEmpty();
    }

    [HumansFact]
    public async Task FollowUp_FailedSend_IsRetriedWithoutStoppingOthers()
    {
        var failing = Add(UserState.Bare);
        var other = Add(UserState.Bare);
        Clock.Advance(Duration.FromDays(7));
        var down = true;
        _email.SendAsync(Arg.Is<EmailMessage>(m => m.UserId == failing), Arg.Any<CancellationToken>())
            .Returns(_ => down ? Task.FromException(new IOException("down")) : Task.CompletedTask);

        var run = () => _service.FollowUpAsync();
        await run.Should().ThrowAsync<AggregateException>();
        (await _repo.GetSignupRemindersAsync()).Should().ContainSingle(r => r.UserId == other);

        down = false;
        await _service.FollowUpAsync();
        (await _repo.GetSignupRemindersAsync()).Should().HaveCount(2);
    }

    [HumansFact]
    public async Task SaveSettings_Valid_ChangesTheSchedule()
    {
        _caller.AsUser(Guid.NewGuid());
        var id = Add(UserState.Bare);

        (await _service.SaveSettingsAsync(Settings(1, 2, 3, 4))).Should().BeNull();
        await RunDailyAsync(days: 10);

        _sent.Should().Equal((1, id, First), (2, id, Second), (3, id, Final), (4, id, Deletion));
        await AuditLog.Received(1).LogAsync(UsersAuditActions.SignupReminderSettingsUpdated,
            UnfinishedSignupService.SettingsAuditSubjectType, Guid.Empty, Arg.Any<string>(),
            _caller.UserId!.Value, Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansTheory]
    [Xunit.InlineData(0, 30, 55, 60)]
    [Xunit.InlineData(30, 30, 55, 60)]
    [Xunit.InlineData(7, 55, 55, 60)]
    [Xunit.InlineData(7, 30, 60, 60)]
    public async Task SaveSettings_OutOfOrder_IsRefused(int first, int second, int final, int deletion)
    {
        _caller.AsUser(Guid.NewGuid());

        (await _service.SaveSettingsAsync(Settings(first, second, final, deletion)))
            .Should().Be(UnfinishedSignupService.SettingsRefused);

        (await _service.GetSettingsAsync()).Should().BeEquivalentTo(new SignupReminderSettings());
    }

    [HumansFact]
    public async Task SaveSettings_OrdinaryMember_IsDenied()
    {
        _caller.AsUser(Guid.NewGuid());
        var service = new UnfinishedSignupService(_repo, _users, Substitute.For<IConsentService>(), null!, _email,
            TestUsersEmails.Create(), TestUsersCaller.Create(_caller, Substitute.For<ISystemRoleService>()), AuditLog,
            Clock, NullLogger<UnfinishedSignupService>.Instance);

        var save = () => service.SaveSettingsAsync(Settings(1, 2, 3, 4));

        await save.Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansTheory]
    [Xunit.InlineData(true)]
    [Xunit.InlineData(false)]
    public async Task SignupReminder_AccountErasedOrMerged_IsRemoved(bool erased)
    {
        var user = SeedUser();
        await Db.SaveChangesAsync();
        await _repo.SetSignupReminderAsync(user.Id, SignupReminderStage.First, Day0);

        if (erased)
            await _repo.ApplyExpiredDeletionAnonymizationAsync(user.Id);
        else
            await _repo.AnonymizeForMergeAsync(user.Id, Guid.NewGuid(), Day0);

        (await _repo.GetSignupRemindersAsync()).Should().BeEmpty();
    }

    private static SignupReminderSettings Settings(int first, int second, int final, int deletion) => new()
    {
        FirstReminderDays = first,
        SecondReminderDays = second,
        FinalWarningDays = final,
        DeletionDays = deletion,
    };

    private Guid Add(UserState state, Instant? signedIn = null)
    {
        var id = Guid.NewGuid();
        var named = state != UserState.Bare;
        _people[id] = UserInfoFixtures.FromUser(new User
        {
            Id = id,
            State = state,
            BurnerName = named ? "Burner" : null,
            FirstName = named ? "First" : null,
            LastName = named ? "Last" : null,
            LastSignInAt = signedIn ?? Day0,
        }, [UserEmailFixtures.Primary(id, $"{id:N}@example.com")], UserFixtures.Profile());
        return id;
    }

    /// <summary>One run a day, today included; the clock ends on the day after the last run.</summary>
    private async Task RunDailyAsync(int days)
    {
        for (var day = 0; day <= days; day++)
        {
            await _service.FollowUpAsync();
            Clock.Advance(Duration.FromDays(1));
        }
    }
}
