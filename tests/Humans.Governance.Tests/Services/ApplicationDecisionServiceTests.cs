using Humans.Base.Demo;
using Humans.Governance.Services.Demo;
using Humans.Base.Extensions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using System.Globalization;
using Humans.Governance.Models;
using System.Text.Json;
using System.Security.Claims;
using Humans.Governance.Controllers;
using Humans.Base;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Xunit;
using Humans.Auth.Contracts;
using Humans.Governance.Domain;
using Humans.Governance.Services.Dtos;
using NodaTime.Testing;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Humans.Audit.Contracts;
using Humans.Governance.Contracts;
using Humans.Google.Contracts;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NSubstitute;
using Humans.Base.Authorization;
using Humans.Base.Constants;
using Humans.Governance.Services;
using Humans.Base.Enums;
using MemberApplication = Humans.Governance.Domain.Application;
using Humans.Email.Contracts;
using Humans.Notifications.Contracts;
using Humans.Users.Contracts;
using Humans.Governance.Tests.Infrastructure;
using Humans.Governance.Data;


namespace Humans.Governance.Tests.Services;

public sealed class ApplicationDecisionServiceTests : IDisposable
{

    [HumansTheory]
    [InlineData("governance:assembly")]
    [InlineData("governance:item:secretary")]
    [InlineData("governance:application")]
    public async Task DemoWorld_InterruptedLedger_ReusesGovernanceRows(string boundary)
    {
        using var votes = new AssemblyVoteServiceFixture();
        votes.Clock.Reset(_clock.GetCurrentInstant());
        var applicant = Guid.NewGuid();
        var made = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var planned = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var world = Substitute.For<IDemoWorld>();
        world.ActorUserId.Returns(Guid.NewGuid());
        world.MadeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
            Task.FromResult<IReadOnlyDictionary<string, Guid>>(string.Equals(call.Arg<string>(), DemoCast.HumanKeyPrefix, StringComparison.Ordinal)
                ? new Dictionary<string, Guid>(StringComparer.Ordinal) { [DemoCast.HumanKey(40)] = applicant }
                : made.Where(pair => pair.Key.StartsWith(call.Arg<string>(), StringComparison.Ordinal))
                    .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)));
        var interrupt = true;
        world.EnsureAsync(Arg.Any<string>(), Arg.Any<Func<Guid, CancellationToken, Task<bool>>>(),
            Arg.Any<Func<Guid, CancellationToken, Task<Guid>>>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            var key = call.Arg<string>();
            var ct = call.Arg<CancellationToken>();
            if (made.TryGetValue(key, out var existing)
                && await call.ArgAt<Func<Guid, CancellationToken, Task<bool>>>(1)(existing, ct)) return existing;
            if (!planned.TryGetValue(key, out var id)) planned[key] = id = Guid.NewGuid();
            var created = await call.ArgAt<Func<Guid, CancellationToken, Task<Guid>>>(2)(id, ct);
            if (interrupt && string.Equals(key, boundary, StringComparison.Ordinal))
            {
                interrupt = false;
                throw new IOException("Ledger update interrupted");
            }
            made[key] = created;
            return created;
        });
        var story = new GovernanceDemoStory(votes.Service, _service, FixedOrgTimeZone.Madrid, _clock);
        votes.Caller.Context.AsSystem("demo");
        _caller.Context.AsSystem("demo");

        await FluentActions.Awaiting(() => story.TellAsync(world, CancellationToken.None)).Should().ThrowAsync<IOException>();
        await story.TellAsync(world, CancellationToken.None);
        await story.TellAsync(world, CancellationToken.None);

        (await votes.Service.GetAssembliesAsync()).Should().ContainSingle();
        (await votes.AsBoard().GetAllForAdminAsync()).Should().HaveCount(4);
        var application = (await _governanceDb.Applications.AsNoTracking().ToListAsync()).Should().ContainSingle().Which;
        application.UserId.Should().Be(applicant);
        application.Status.Should().Be(ApplicationStatus.Submitted);
        made.Should().HaveCount(6);
        foreach (var (key, id) in made) id.Should().Be(planned[key]);
        votes.Email.ReceivedCalls().Should().BeEmpty();
        votes.Notifications.ReceivedCalls().Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData(ApplicationMutation.Approve)]
    [InlineData(ApplicationMutation.Reject)]
    public async Task CanonicalNoticeRecipients_ApplicationDecision(ApplicationMutation decision)
    {
        var source = Guid.NewGuid();
        var live = Guid.NewGuid();
        _userService.GetUserInfoAsync(source, Arg.Any<CancellationToken>()).Returns(UserInfo.Create(
            new User { Id = live, BurnerName = "Live", PreferredLanguage = "es" },
            [new UserEmail { UserId = live, Email = "live@example.org", IsVerified = true, IsPrimary = true }], [], null));
        var notices = _service;
        var application = new MemberApplication { Id = Guid.NewGuid(), UserId = source, MembershipTier = MembershipTier.Colaborador };

        if (decision == ApplicationMutation.Approve)
            await notices.SendApprovalAsync(application, CancellationToken.None);
        else
            await notices.SendRejectionAsync(application, "Reason", CancellationToken.None);

        var recipients = _notificationService.ReceivedCalls().SelectMany(call => (IReadOnlyList<Guid>)call.GetArguments()[4]!).ToList();
        recipients.Should().Equal(live);
        _emailService.ReceivedCalls().Should().ContainSingle().Which.GetArguments()[0]
            .Should().BeOfType<EmailMessage>().Which.UserId.Should().Be(live);
    }

    public enum ApplicationMutation
    {
        Approve,
        Reject,
    }

    private const string ValidMotivation = "I want to contribute to the collective and support its members.";
    private const AsociadoCriteria Criteria = AsociadoCriteria.EventLead | AsociadoCriteria.SustainedRole;

    private readonly FakeClock _clock = new(Instant.FromUtc(2026, 3, 1, 12, 0));
    private readonly IAuditLogService _auditLog = Substitute.For<IAuditLogService>();

    private readonly TestDbContextFactory<GovernanceDbContext> _governanceDbFactory =
        new(TestDbOptions.InMemory<GovernanceDbContext>());

    private readonly GovernanceDbContext _governanceDb;

    private Task SaveAllAsync(CancellationToken ct = default) => _governanceDb.SaveChangesAsync(ct);

    private void ClearAllTrackers() => _governanceDb.ChangeTracker.Clear();

    public void Dispose() => _governanceDb.Dispose();

    private readonly ApplicationRepository _repository;
    private readonly IUserService _userService;
    private readonly IEmailService _emailService = Substitute.For<IEmailService>();
    private readonly GovernanceEmails _emailMessages = TestGovernanceEmails.Create();
    private readonly INotificationEmitter _notificationService = Substitute.For<INotificationEmitter>();
    private readonly IGoogleGroupSync _groupSync = Substitute.For<IGoogleGroupSync>();
    private readonly ISystemRoleService _systemRoleService = Substitute.For<ISystemRoleService>();
    private readonly CachingGovernanceManagement _badgeCache = new(
        Substitute.For<IServiceScopeFactory>(), NullLogger<CachingGovernanceManagement>.Instance);
    private readonly CachingGovernanceService _tierCache;
    private readonly TestGovernanceCaller _caller;
    private readonly ApplicationDecisionService _service;

    public ApplicationDecisionServiceTests()
    {
        _governanceDb = _governanceDbFactory.CreateDbContext();
        _repository = new ApplicationRepository(_governanceDbFactory);

        // No test seeds a user through the fixture — every user read that matters is stubbed
        // per-test below — so the default is an empty map rather than a DB-backed stitcher.
        _userService = Substitute.For<IUserService>();
        _userService.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IReadOnlyDictionary<Guid, UserInfo>>(new Dictionary<Guid, UserInfo>()));
        _systemRoleService.GetActiveUserIdsInRoleAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([]));
        _tierCache = new CachingGovernanceService(
            Substitute.For<IServiceScopeFactory>(), new FakeClock(default), NullLogger<CachingGovernanceService>.Instance);

        _caller = new TestGovernanceCaller(_userService, _systemRoleService);
        _service = CreateService();
    }

    private ApplicationDecisionService AsMember(Guid userId)
    {
        _caller.AsMember(userId);
        return _service;
    }

    private ApplicationDecisionService AsBoard(Guid? userId = null)
    {
        _caller.AsBoard(userId);
        return _service;
    }

    private ApplicationDecisionService AsAdmin(Guid userId)
    {
        _caller.AsAdmin(userId);
        return _service;
    }

    private ApplicationDecisionService CreateService(
        IApplicationRepository? repository = null) => new(
        repository ?? _repository,
        _userService,
        _systemRoleService,
        _caller.Caller,
        _auditLog,
        _emailService,
        _emailMessages,
        _notificationService,
        Substitute.For<INotificationAutoResolve>(),
        new GovernanceBodySync(new GovernanceBodyRepository(_governanceDbFactory), _groupSync, Substitute.For<IGoogleSyncWrite>()),
        _tierCache,
        _badgeCache,
        _clock,
        NullLogger<ApplicationDecisionService>.Instance);

    private MembershipTierService CreateTierService() =>
        new(new ApplicationRepository(_governanceDbFactory), _repository, _userService, _auditLog, _tierCache, _clock);

    private void PrimeVotingBadges(params Guid[] boardMemberIds)
    {
        foreach (var id in boardMemberIds) _badgeCache.Set(id, -1);
    }

    private bool VotingBadgeCached(Guid boardMemberId) =>
        _badgeCache.ContainsKey(boardMemberId);

    [HumansFact]
    public async Task SubmitAsync_ValidColaborador_CreatesApplication()
    {
        var userId = Guid.NewGuid();

        var result = await AsMember(userId).SubmitAsync(MembershipTier.Colaborador, ValidMotivation,
            "Extra info", null, null, Criteria, "en");

        result.Success.Should().BeTrue();
        result.ApplicationId.Should().NotBeNull();
        var app = await _governanceDb.Applications.FirstAsync();
        app.MembershipTier.Should().Be(MembershipTier.Colaborador);
        app.Motivation.Should().Be(ValidMotivation);
        app.Status.Should().Be(ApplicationStatus.Submitted);
    }

    [HumansFact]
    public async Task SubmitAsync_Asociado_IncludesExtraFields()
    {
        var userId = Guid.NewGuid();

        await AsMember(userId).SubmitAsync(MembershipTier.Asociado, ValidMotivation,
            null, "My contribution", "I understand the role", Criteria, "es");

        var app = await _governanceDb.Applications.FirstAsync();
        app.SignificantContribution.Should().Be("My contribution");
        app.RoleUnderstanding.Should().Be("I understand the role");
        app.AsociadoCriteria.Should().Be(Criteria);
    }

    [HumansFact]
    public async Task SubmitAsync_Colaborador_ExcludesAsociadoFields()
    {
        var userId = Guid.NewGuid();

        await AsMember(userId).SubmitAsync(MembershipTier.Colaborador, ValidMotivation,
            null, "Should be ignored", "Also ignored", Criteria, "en");

        var app = await _governanceDb.Applications.FirstAsync();
        app.SignificantContribution.Should().BeNull();
        app.RoleUnderstanding.Should().BeNull();
        app.AsociadoCriteria.Should().BeNull();
    }

    [HumansFact]
    public async Task SubmitAsync_AlreadyPending_ReturnsError()
    {
        var userId = Guid.NewGuid();
        await SeedSubmittedApplicationAsync(userId);

        var result = await AsMember(userId).SubmitAsync(MembershipTier.Colaborador, ValidMotivation,
            null, null, null, Criteria, "en");

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("AlreadyPending");
    }

    [HumansFact]
    public async Task SubmitAsync_ConcurrentPosts_CreateOnlyOneSubmittedApplication()
    {
        var pause = new PauseFirstApplicationSave();
        var options = new DbContextOptionsBuilder<GovernanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(pause).Options;
        var repository = new ApplicationRepository(new TestDbContextFactory<GovernanceDbContext>(options));
        var userId = Guid.NewGuid();
        _caller.AsMember(userId);
        var first = CreateService(repository).SubmitAsync(MembershipTier.Colaborador,
            ValidMotivation, null, null, null, Criteria, "en");
        Task<ApplicationDecisionResult> second;
        try
        {
            await Task.WhenAny(first, pause.Entered.Task).WaitAsync(TimeSpan.FromSeconds(10));
            if (first.IsCompleted) await first;
            pause.Entered.Task.IsCompleted.Should().BeTrue("the first application save must be paused");
            second = CreateService(repository).SubmitAsync(MembershipTier.Asociado,
                ValidMotivation, null, "An active contribution", "I understand the role", Criteria, "en");
        }
        finally
        {
            pause.Resume.TrySetResult();
        }
        var results = await Task.WhenAll(first, second);

        await using var db = new GovernanceDbContext(options);
        var stored = (await db.Applications.ToListAsync()).Should().ContainSingle().Subject;
        stored.UserId.Should().Be(userId);
        stored.Status.Should().Be(ApplicationStatus.Submitted);
        results.Should().ContainSingle(result => result.Success);
        results.Should().ContainSingle(result => string.Equals(result.ErrorKey, "AlreadyPending", StringComparison.Ordinal));
    }

    private sealed class PauseFirstApplicationSave : SaveChangesInterceptor
    {
        private int _paused;
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<MemberApplication>()
                    .Any(entry => entry.State == EntityState.Added)
                && Interlocked.CompareExchange(ref _paused, 1, 0) == 0)
            {
                Entered.TrySetResult();
                await Resume.Task.WaitAsync(cancellationToken);
            }
            return result;
        }
    }

    [HumansFact]
    public async Task SubmitAsync_VolunteerTier_ReturnsInvalidTier()
    {
        var result = await AsMember(Guid.NewGuid()).SubmitAsync(MembershipTier.Volunteer, ValidMotivation,
            null, null, null, Criteria, "en");

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("InvalidTier");
        (await _governanceDb.Applications.CountAsync()).Should().Be(0);
    }

    [HumansFact]
    public async Task SubmitAsync_AsociadoMissingRequiredFields_ReturnsFieldError()
    {
        var result = await AsMember(Guid.NewGuid()).SubmitAsync(MembershipTier.Asociado, ValidMotivation,
            null, "   ", null, Criteria, "en");

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("SignificantContributionRequired");
        (await _governanceDb.Applications.CountAsync()).Should().Be(0);
    }

    [HumansFact]
    public async Task SubmitAsync_AsociadoWithoutKnownCriterion_ReturnsCriteriaRequired()
    {
        // None is an empty form; 32 is a forged checkbox value no policy criterion has.
        foreach (var criteria in new[] { AsociadoCriteria.None, (AsociadoCriteria)32 })
        {
            var result = await AsMember(Guid.NewGuid()).SubmitAsync(MembershipTier.Asociado, ValidMotivation,
                null, "My contribution", "I understand the role", criteria, "en");

            result.ErrorKey.Should().Be("AsociadoCriteriaRequired");
        }

        (await _governanceDb.Applications.CountAsync()).Should().Be(0);
    }

    [HumansFact]
    public async Task SubmitAsync_InvalidatesBoardVotingBadges()
    {
        var userId = Guid.NewGuid();
        var boardMemberId = Guid.NewGuid();
        _systemRoleService.GetActiveUserIdsInRoleAsync(RoleNames.Board, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([boardMemberId]));
        PrimeVotingBadges(boardMemberId);

        var result = await AsMember(userId).SubmitAsync(MembershipTier.Colaborador, ValidMotivation,
            null, null, null, Criteria, "en");

        result.Success.Should().BeTrue();
        VotingBadgeCached(boardMemberId).Should().BeFalse();
    }

    [HumansTheory]
    [InlineData(49, 1000, 2000, 2000, "MotivationLength")]
    [InlineData(50, 1000, 2000, 2000, null)]
    [InlineData(2000, 1000, 2000, 2000, null)]
    [InlineData(2001, 1000, 2000, 2000, "MotivationLength")]
    [InlineData(50, 1001, 2000, 2000, "AdditionalInfoTooLong")]
    [InlineData(50, 1000, 2001, 2000, "SignificantContributionTooLong")]
    [InlineData(50, 1000, 2000, 2001, "RoleUnderstandingTooLong")]
    public async Task Submit_FieldLimits_MatchPreflight(
        int motivationLength, int additionalLength, int contributionLength, int roleLength, string? errorKey)
    {
        var motivation = new string('m', motivationLength);
        var additional = new string('a', additionalLength);
        var contribution = new string('c', contributionLength);
        var role = new string('r', roleLength);
        var expectedSuccess = errorKey is null;

        var preflight = _service.ValidateSubmission(MembershipTier.Asociado, motivation, contribution, role, Criteria, additional);
        var submitted = await AsMember(Guid.NewGuid()).SubmitAsync(MembershipTier.Asociado, motivation,
            additional, contribution, role, Criteria, "en");

        preflight.Success.Should().Be(expectedSuccess);
        preflight.ErrorKey.Should().Be(errorKey);
        submitted.Success.Should().Be(expectedSuccess);
        submitted.ErrorKey.Should().Be(errorKey);
        (await _governanceDb.Applications.CountAsync()).Should().Be(expectedSuccess ? 1 : 0);
    }

    public static TheoryData<string, string?, string> InvalidMotivations()
    {
        var data = new TheoryData<string, string?, string>();
        foreach (var culture in CultureCatalog.SupportedCultureCodes)
        {
            data.Add(culture, null, "Governance_Application_MotivationRequired");
            data.Add(culture, "short", "Governance_Application_MotivationLength");
        }
        return data;
    }

    [HumansTheory]
    [MemberData(nameof(InvalidMotivations))]
    public async Task Create_InvalidMotivation_ShowsLocalizedError(string culture, string? motivation, string resourceKey)
    {
        using var cultureScope = new CultureScope(culture);
        var registrations = new ServiceCollection().AddLogging().AddLocalization();
        registrations.AddControllers().AddDataAnnotationsLocalization(options =>
            options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));
        using var services = registrations.BuildServiceProvider();
        var governanceLocalizer = services.GetRequiredService<IStringLocalizer<GovernanceResource>>();
        var viewerId = Guid.NewGuid();
        _userService.GetUserInfoAsync(viewerId, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<UserInfo?>(UserInfoFixtures.FromUser(new User { Id = viewerId })));
        var controller = new GovernanceApplicationsController(_service, CreateTierService(), _userService, governanceLocalizer,
            NullLogger<GovernanceApplicationsController>.Instance, _clock)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    RequestServices = services,
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, viewerId.ToString())], "Test")),
                },
            },
        };
        controller.TempData = new TempDataDictionary(controller.HttpContext, Substitute.For<ITempDataProvider>());
        var model = new ApplicationCreateViewModel { Motivation = motivation, ConfirmAccuracy = true };
        services.GetRequiredService<IObjectModelValidator>().Validate(controller.ControllerContext, null, string.Empty, model);
        controller.ModelState.IsValid.Should().BeTrue("MVC must not short-circuit with an English implicit-required message");

        _caller.AsMember(viewerId);
        (await controller.Create(model)).Should().BeOfType<ViewResult>();

        var expected = governanceLocalizer[resourceKey];
        expected.ResourceNotFound.Should().BeFalse();
        controller.ModelState[nameof(model.Motivation)]!.Errors.Should().ContainSingle()
            .Which.ErrorMessage.Should().Be(expected.Value);
        (await _governanceDb.Applications.CountAsync()).Should().Be(0);
    }

    [HumansFact]
    public async Task WithdrawAsync_SubmittedApplication_SetsWithdrawn()
    {
        var userId = Guid.NewGuid();
        var boardMemberId = Guid.NewGuid();
        _systemRoleService.GetActiveUserIdsInRoleAsync(RoleNames.Board, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([boardMemberId]));
        var app = await SeedSubmittedApplicationAsync(userId);
        PrimeVotingBadges(boardMemberId);

        var result = await AsMember(userId).WithdrawAsync(app.Id);

        result.Success.Should().BeTrue();
        ClearAllTrackers();
        var updated = await _governanceDb.Applications.FirstAsync(a => a.Id == app.Id);
        updated.Status.Should().Be(ApplicationStatus.Withdrawn);
        await _auditLog.Received(1).LogAsync(GovernanceAuditActions.TierApplicationWithdrawn,
            Arg.Any<string>(), app.Id, Arg.Any<string>(), userId);
        VotingBadgeCached(boardMemberId).Should().BeFalse();
    }

    [HumansFact]
    public async Task EraseForUserAsync_OpenApplication_WithdrawsIt()
    {
        var userId = Guid.NewGuid();
        var boardMemberId = Guid.NewGuid();
        var decided = await SeedSubmittedApplicationAsync(userId);
        decided.Approve(boardMemberId, null, _clock);
        var open = await SeedSubmittedApplicationAsync(userId);
        await SeedBoardVoteAsync(open.Id);
        var somebodyElses = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        PrimeVotingBadges(boardMemberId);

        await _service.EraseForUserAsync(userId, CancellationToken.None);

        ClearAllTrackers();
        (await _governanceDb.Applications.ToDictionaryAsync(a => a.Id, a => a.Status)).Should().BeEquivalentTo(
            new Dictionary<Guid, ApplicationStatus>
            {
                [decided.Id] = ApplicationStatus.Approved,
                [open.Id] = ApplicationStatus.Withdrawn,
                [somebodyElses.Id] = ApplicationStatus.Submitted,
            });
        (await _governanceDb.BoardVotes.CountAsync()).Should().Be(0);
        VotingBadgeCached(boardMemberId).Should().BeFalse();
        await _auditLog.Received(1).LogAsync(GovernanceAuditActions.TierApplicationWithdrawn,
            GovernanceAuditSubjectTypes.Application, open.Id, Arg.Any<string>());
    }

    [HumansFact]
    public async Task WithdrawAsync_NotSubmitted_ReturnsError()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        app.Withdraw(_clock);
        await SaveAllAsync();

        var result = await AsMember(userId).WithdrawAsync(app.Id);

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("CannotWithdraw");
    }

    [HumansFact]
    public async Task WithdrawAsync_WrongUser_ReturnsNotFound()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);

        var result = await AsMember(Guid.NewGuid()).WithdrawAsync(app.Id);

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("NotFound");
    }

    [HumansFact]
    public async Task GetApplicationDetail_NoLongerSubmitted_OffersNoActions()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);

        (await AsMember(userId).GetUserApplicationDetailAsync(app.Id))!.CanWithdraw.Should().BeTrue();
        (await AsBoard().GetApplicationDetailAsync(app.Id))!.CanApproveReject.Should().BeTrue();
        (await _service.GetUserApplicationsAsync(userId)).Should().Contain(a => a.Status == ApplicationStatus.Submitted);

        app.Withdraw(_clock);
        await SaveAllAsync();
        ClearAllTrackers();

        (await AsMember(userId).GetUserApplicationDetailAsync(app.Id))!.CanWithdraw.Should().BeFalse();
        (await AsBoard().GetApplicationDetailAsync(app.Id))!.CanApproveReject.Should().BeFalse();
        (await _service.GetUserApplicationsAsync(userId)).Should().NotContain(a => a.Status == ApplicationStatus.Submitted);
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetAdminStats_WithdrawnApplications_AreNotCounted(bool populated)
    {
        if (populated)
        {
            var applicantId = Guid.NewGuid();
            await SeedSubmittedApplicationAsync(applicantId);
            var approvedColaborador = await SeedSubmittedApplicationAsync(applicantId);
            approvedColaborador.Approve(Guid.NewGuid(), null, _clock);
            var approvedAsociado = await SeedSubmittedApplicationAsync(Guid.NewGuid(), MembershipTier.Asociado);
            approvedAsociado.Approve(Guid.NewGuid(), null, _clock);
            var rejected = await SeedSubmittedApplicationAsync(Guid.NewGuid(), MembershipTier.Asociado);
            rejected.Reject(Guid.NewGuid(), "Reason", _clock);
            var withdrawnColaborador = await SeedSubmittedApplicationAsync(Guid.NewGuid());
            withdrawnColaborador.Withdraw(_clock);
            var withdrawnAsociado = await SeedSubmittedApplicationAsync(Guid.NewGuid(), MembershipTier.Asociado);
            withdrawnAsociado.Withdraw(_clock);
            await SaveAllAsync();
        }

        var result = await AsBoard().GetAdminStatsAsync();

        result.Should().Be(populated
            ? new ApplicationAdminStats(4, 2, 1, 2, 2)
            : new ApplicationAdminStats(0, 0, 0, 0, 0));
    }

    [HumansFact]
    public async Task ApproveAsync_SubmittedApplication_SetsApproved()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedBoardVoteAsync(app.Id);

        var result = await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, "Approved", new LocalDate(2026, 3, 1));

        result.Success.Should().BeTrue();
        ClearAllTrackers();
        var updated = await _governanceDb.Applications.FirstAsync(a => a.Id == app.Id);
        updated.Status.Should().Be(ApplicationStatus.Approved);
    }

    [HumansTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task Finalize_StoresTheExplicitBoardMeetingDate(bool approve, bool earlierMeeting)
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedBoardVoteAsync(app.Id);
        var meetingDate = earlierMeeting ? new LocalDate(2026, 2, 20) : new LocalDate(2026, 3, 1);

        var result = approve
            ? await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, meetingDate)
            : await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "reason", meetingDate);

        result.Success.Should().BeTrue();
        ClearAllTrackers();
        var updated = await _governanceDb.Applications.FirstAsync(a => a.Id == app.Id);
        updated.BoardMeetingDate.Should().Be(meetingDate);
    }

    [HumansFact]
    public async Task ApproveAsync_SetsTermExpiry()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedBoardVoteAsync(app.Id);

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        ClearAllTrackers();
        var updated = await _governanceDb.Applications.FirstAsync(a => a.Id == app.Id);
        var today = _clock.GetCurrentInstant().InUtc().Date;
        var expectedExpiry = TermExpiryCalculator.ComputeTermExpiry(today);
        updated.TermExpiresAt.Should().Be(expectedExpiry);
    }

    [HumansFact]
    public async Task Approve_SubmittedApplication_IsAudited()
    {
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid(), MembershipTier.Asociado);
        var reviewerId = Guid.NewGuid();
        await SeedBoardVoteAsync(application.Id);

        await AsAdmin(reviewerId).ApproveAsync(application.Id, "Approved", new LocalDate(2026, 3, 1));

        await _auditLog.Received(1).LogAsync(
            GovernanceAuditActions.TierApplicationApproved,
            GovernanceAuditSubjectTypes.Application,
            application.Id,
            "Asociado application approved",
            reviewerId);
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Approve_TierSaveFails_ChangesNothing(bool existingTier)
    {
        var interceptor = new RejectTierGrantSave();
        var factory = new TestDbContextFactory<GovernanceDbContext>(new DbContextOptionsBuilder<GovernanceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(interceptor).Options);
        var application = new MemberApplication
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            MembershipTier = MembershipTier.Asociado,
            Motivation = "Motivation",
            SubmittedAt = _clock.GetCurrentInstant(),
            UpdatedAt = _clock.GetCurrentInstant(),
        };
        var voterId = Guid.NewGuid();
        await using (var seed = await factory.CreateDbContextAsync())
        {
            seed.Applications.Add(application);
            seed.BoardVotes.Add(new BoardVote
            {
                Id = Guid.NewGuid(),
                ApplicationId = application.Id,
                BoardMemberUserId = voterId,
                Vote = VoteChoice.Yay,
                VotedAt = _clock.GetCurrentInstant(),
            });
            if (existingTier) seed.MembershipTiers.Add(new MembershipTierRecord
            {
                UserId = application.UserId,
                Tier = MembershipTier.Volunteer,
                GrantedAt = _clock.GetCurrentInstant(),
            });
            await seed.SaveChangesAsync();
        }
        interceptor.Reject = true;
        var service = CreateService(new ApplicationRepository(factory));
        _caller.AsAdmin();
        var approve = () => service.ApproveAsync(application.Id, null, new LocalDate(2026, 3, 1));

        await approve.Should().ThrowAsync<InvalidOperationException>().WithMessage("Tier grant save failed");
        await using var verify = await factory.CreateDbContextAsync();
        var saved = await verify.Applications.SingleAsync();
        saved.Status.Should().Be(ApplicationStatus.Submitted);
        saved.ResolvedAt.Should().BeNull();
        saved.TermExpiresAt.Should().BeNull();
        (await verify.BoardVotes.SingleAsync()).BoardMemberUserId.Should().Be(voterId);
        var tier = await verify.MembershipTiers.SingleOrDefaultAsync();
        if (existingTier)
        {
            tier!.Tier.Should().Be(MembershipTier.Volunteer);
            tier.GrantedByApplicationId.Should().BeNull();
        }
        else tier.Should().BeNull();
        _auditLog.ReceivedCalls().Should().BeEmpty();
        _groupSync.ReceivedCalls().Should().BeEmpty();
        _emailService.ReceivedCalls().Should().BeEmpty();
        _notificationService.ReceivedCalls().Should().BeEmpty();
    }

    private sealed class RejectTierGrantSave : SaveChangesInterceptor
    {
        public bool Reject { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Reject && eventData.Context?.ChangeTracker.Entries<MembershipTierRecord>()
                .Any(entry => entry.State is EntityState.Added or EntityState.Modified) == true)
                throw new InvalidOperationException("Tier grant save failed");
            return ValueTask.FromResult(result);
        }
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApproveAsync_GrantsTheTierWithTheApplicationsTerm(bool existingTier)
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId, MembershipTier.Asociado);
        await SeedBoardVoteAsync(app.Id);
        if (existingTier)
        {
            _governanceDb.MembershipTiers.Add(new MembershipTierRecord
            {
                UserId = userId,
                Tier = MembershipTier.Volunteer,
                GrantedAt = _clock.GetCurrentInstant() - Duration.FromDays(1),
            });
            await SaveAllAsync();
        }

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        ClearAllTrackers();
        var approved = await _governanceDb.Applications.SingleAsync();
        var row = await _governanceDb.MembershipTiers.SingleAsync();
        row.UserId.Should().Be(userId);
        row.Tier.Should().Be(MembershipTier.Asociado);
        row.GrantedAt.Should().Be(_clock.GetCurrentInstant());
        row.ExpiresAt.Should().Be(approved.TermExpiresAt);
        row.GrantedByApplicationId.Should().Be(app.Id);
        _tierCache.BulkInvalidations.Should().Be(1, "the tier pill must show the new tier");
    }

    [HumansFact]
    public async Task ApproveAsync_LowerTierKeepsTheInTermHigherTier()
    {
        var userId = Guid.NewGuid();
        var asociadoExpiry = new LocalDate(2027, 12, 31);
        var asociado = await SeedSubmittedApplicationAsync(userId, MembershipTier.Asociado);
        asociado.Approve(Guid.NewGuid(), null, _clock);
        asociado.TermExpiresAt = asociadoExpiry;
        var asociadoApp = asociado.Id;
        _governanceDb.MembershipTiers.Add(new MembershipTierRecord
        {
            UserId = userId,
            Tier = MembershipTier.Asociado,
            GrantedAt = _clock.GetCurrentInstant() - Duration.FromDays(30),
            ExpiresAt = asociadoExpiry,
            GrantedByApplicationId = asociadoApp,
        });
        await SaveAllAsync();
        ClearAllTrackers();
        var app = await SeedSubmittedApplicationAsync(userId);
        await SeedBoardVoteAsync(app.Id);

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        ClearAllTrackers();
        (await _governanceDb.Applications.SingleAsync(a => a.Id == app.Id)).Status.Should().Be(ApplicationStatus.Approved);
        var row = await _governanceDb.MembershipTiers.SingleAsync();
        row.Tier.Should().Be(MembershipTier.Asociado);
        row.ExpiresAt.Should().Be(asociadoExpiry);
        row.GrantedByApplicationId.Should().Be(asociadoApp);
        await _auditLog.Received(1).LogAsync(
            GovernanceAuditActions.TierApplicationApproved,
            GovernanceAuditSubjectTypes.Application,
            app.Id,
            "Colaborador application approved; Asociado tier kept until its term ends",
            Arg.Any<Guid>());
    }

    [HumansFact]
    public async Task ApproveAsync_DeletesBoardVotes()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        _governanceDb.BoardVotes.Add(new BoardVote
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            BoardMemberUserId = Guid.NewGuid(),
            Vote = VoteChoice.Yay,
            VotedAt = _clock.GetCurrentInstant(),
        });
        await SaveAllAsync();

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        var votes = await _governanceDb.BoardVotes.Where(v => v.ApplicationId == app.Id).ToListAsync();
        votes.Should().BeEmpty();
    }

    [HumansFact]
    public async Task WithdrawAsync_DeletesBoardVotes()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        _governanceDb.BoardVotes.Add(new BoardVote
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            BoardMemberUserId = Guid.NewGuid(),
            Vote = VoteChoice.Yay,
            Note = "Working note",
            VotedAt = _clock.GetCurrentInstant(),
        });
        await SaveAllAsync();

        await AsMember(userId).WithdrawAsync(app.Id);

        var votes = await _governanceDb.BoardVotes.Where(v => v.ApplicationId == app.Id).ToListAsync();
        votes.Should().BeEmpty();
    }

    [HumansTheory]
    [InlineData(MembershipTier.Colaborador, "colaboradores@nobodies.team")]
    [InlineData(MembershipTier.Asociado, "asociados@nobodies.team")]
    public async Task ApproveAsync_RequestsASyncOfTheTiersBodyGroup(MembershipTier tier, string group)
    {
        await SeedBodyGroupsAsync();
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid(), tier);
        await SeedBoardVoteAsync(app.Id);

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        await _groupSync.Received(1).RequestSyncAsync(Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<GoogleSyncSource>());
        await _groupSync.Received(1).RequestSyncAsync(group, Arg.Any<CancellationToken>(), Arg.Any<GoogleSyncSource>());
    }

    private async Task SeedBodyGroupsAsync()
    {
        var bodies = new GovernanceBodyRepository(_governanceDbFactory);
        foreach (var (body, prefix) in new[] { (GovernanceBody.Asociados, "asociados"), (GovernanceBody.Colaboradores, "colaboradores") })
            await bodies.ReplaceAsync(new GovernanceBodyLinks { Body = body, GoogleGroupPrefix = prefix });
    }

    [HumansFact]
    public async Task ApproveAsync_InvalidatesEveryVoterBadge()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var voter1 = Guid.NewGuid();
        var voter2 = Guid.NewGuid();
        var nonVoter = Guid.NewGuid();
        _systemRoleService.GetActiveUserIdsInRoleAsync(RoleNames.Board, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([voter1, voter2, nonVoter]));
        await _governanceDb.BoardVotes.AddRangeAsync(
            new BoardVote
            {
                Id = Guid.NewGuid(),
                ApplicationId = app.Id,
                BoardMemberUserId = voter1,
                Vote = VoteChoice.Yay,
                VotedAt = _clock.GetCurrentInstant(),
            },
            new BoardVote
            {
                Id = Guid.NewGuid(),
                ApplicationId = app.Id,
                BoardMemberUserId = voter2,
                Vote = VoteChoice.No,
                VotedAt = _clock.GetCurrentInstant(),
            });
        await SaveAllAsync();
        PrimeVotingBadges(voter1, voter2, nonVoter);

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        VotingBadgeCached(voter1).Should().BeFalse();
        VotingBadgeCached(voter2).Should().BeFalse();
        VotingBadgeCached(nonVoter).Should().BeFalse();
    }

    [HumansFact]
    public async Task ApproveAsync_NotSubmitted_ReturnsError()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        app.Withdraw(_clock);
        await SaveAllAsync();

        var result = await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("NotSubmitted");
    }

    [HumansFact]
    public async Task ApproveAsync_NoBoardVotes_ReturnsNoVotesWithoutFinalizing()
    {
        // The guard lives here (not as a controller pre-check) so it reads the same
        // state as the mutation — no TOCTOU window between check and finalize.
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());

        var result = await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("NoVotes");
        ClearAllTrackers();
        var unchanged = await _governanceDb.Applications.FirstAsync(a => a.Id == app.Id);
        unchanged.Status.Should().Be(ApplicationStatus.Submitted);
    }

    [HumansTheory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Reject_BlankNote_ChangesNothing(string reason)
    {
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedBoardVoteAsync(application.Id);

        var result = await AsAdmin(Guid.NewGuid()).RejectAsync(application.Id, reason, new LocalDate(2026, 3, 1));

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("DecisionNoteRequired");
        ClearAllTrackers();
        var stored = await _governanceDb.Applications.SingleAsync(app => app.Id == application.Id);
        stored.Status.Should().Be(ApplicationStatus.Submitted);
        (await _governanceDb.BoardVotes.CountAsync(vote => vote.ApplicationId == application.Id)).Should().Be(1);
        _auditLog.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task RejectAsync_NoBoardVotes_ReturnsNoVotesWithoutFinalizing()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());

        var result = await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "reason", new LocalDate(2026, 3, 1));

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("NoVotes");
        ClearAllTrackers();
        var unchanged = await _governanceDb.Applications.FirstAsync(a => a.Id == app.Id);
        unchanged.Status.Should().Be(ApplicationStatus.Submitted);
    }

    [HumansFact]
    public async Task ApproveAsync_NotFound_ReturnsError()
    {
        var result = await AsAdmin(Guid.NewGuid()).ApproveAsync(Guid.NewGuid(), null, new LocalDate(2026, 3, 1));

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("NotFound");
    }

    [HumansTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Finalize_EmailFails_DecisionStillStands(
        bool approve, bool deliveryFailure)
    {
        var userId = Guid.NewGuid();
        var reviewerId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        await SeedBoardVoteAsync(app.Id);
        if (deliveryFailure)
        {
            var user = new User { Id = userId, BurnerName = "Applicant", PreferredLanguage = "en" };
            _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>()).Returns(UserInfoFixtures.FromUser(user).WithEmail("applicant@example.com"));
            _emailService.SendAsync(Arg.Any<EmailMessage>())
                .Returns(Task.FromException(new IOException("email delivery unavailable")));
        }
        else
        {
            _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
                .Returns(new ValueTask<UserInfo?>(Task.FromException<UserInfo?>(new IOException("user lookup unavailable"))));
        }

        var result = approve
            ? await AsAdmin(reviewerId).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1))
            : await AsAdmin(reviewerId).RejectAsync(app.Id, "Reason", new LocalDate(2026, 3, 1));

        result.Success.Should().BeTrue();
        ClearAllTrackers();
        var persisted = await _governanceDb.Applications.FindAsync(app.Id);
        persisted!.Status.Should().Be(approve ? ApplicationStatus.Approved : ApplicationStatus.Rejected);
        await _auditLog.Received(1).LogAsync(
            approve ? GovernanceAuditActions.TierApplicationApproved : GovernanceAuditActions.TierApplicationRejected,
            GovernanceAuditSubjectTypes.Application, app.Id, Arg.Any<string>(), reviewerId,
            Arg.Any<Guid?>(), Arg.Any<string?>());
        await _notificationService.Received(1).SendAsync(
            approve ? GovernanceNotificationSources.ApplicationApproved : GovernanceNotificationSources.ApplicationRejected,
            NotificationClass.Informational, NotificationPriority.Normal, Arg.Any<string>(),
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 1 && ids[0] == userId),
            Arg.Any<string?>(), "/Governance/Applications", "View application",
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task DecisionNotices_UseRecipientLanguageEvenWhenEmailDeliveryFails(bool approve, bool emailFailure)
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        await SeedBoardVoteAsync(app.Id);
        _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
            .Returns(UserInfoFixtures.FromUser(new User { Id = userId, BurnerName = "Applicant", PreferredLanguage = "es" }).WithEmail("applicant@example.com"));

        if (emailFailure)
            _emailService.SendAsync(Arg.Any<EmailMessage>())
                .Returns(Task.FromException(new IOException("Email delivery unavailable")));

        var result = approve
            ? await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1))
            : await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "Reason", new LocalDate(2026, 3, 1));

        result.Success.Should().BeTrue();
        var args = _notificationService.ReceivedCalls().Single().GetArguments();
        args[0].Should().Be(approve ? GovernanceNotificationSources.ApplicationApproved : GovernanceNotificationSources.ApplicationRejected);
        ((IReadOnlyList<Guid>)args[4]!).Should().ContainSingle().Which.Should().Be(userId);
        var resources = new System.Resources.ResourceManager(typeof(GovernanceResource));
        string Notice(string key, CultureInfo culture) =>
            string.Format(culture, resources.GetString(key, culture)!, MembershipTier.Colaborador);
        var recipientCulture = CultureInfo.GetCultureInfo("es");
        var titleKey = approve ? "Governance_Notification_ApplicationApproved" : "Governance_Notification_ApplicationRejected";
        args[3].Should().Be(Notice(titleKey, recipientCulture))
            .And.NotBe(Notice(titleKey, CultureInfo.InvariantCulture));
        args[5].Should().Be(Notice(titleKey + "Body", recipientCulture));
        args[6].Should().Be("/Governance/Applications");
        args[7].Should().Be(resources.GetString("Governance_Notification_ViewApplication", recipientCulture));
        await _userService.Received(1).GetUserInfoAsync(userId, Arg.Any<CancellationToken>());
    }

    [HumansTheory]
    [InlineData(true, "en", "en")]
    [InlineData(true, "es", "es")]
    [InlineData(true, "", "en")]
    [InlineData(true, " ", "en")]
    [InlineData(true, "not a culture!", "en")]
    [InlineData(true, "fr-FR", "en")]
    [InlineData(false, "fr-FR", "en")]
    public async Task Decision_EmailsApplicantViaUserServiceLookup(bool approve, string language, string expectedCulture)
    {
        using var actorCulture = new CultureScope("fr");
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        await SeedBoardVoteAsync(app.Id);
        var user = new User
        {
            Id = userId,
            DisplayName = "Alice",
            // UserInfo.BurnerName reads User.BurnerName, so it is seeded there.
            BurnerName = "Alice",
            UserName = "alice@test.com",
            PreferredLanguage = language,
        };
        _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>()).Returns(UserInfoFixtures.FromUser(user).WithEmail("alice@test.com"));

        var result = approve
            ? await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1))
            : await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "Reason", new LocalDate(2026, 3, 1));
        result.Success.Should().BeTrue();
        var templateName = approve ? "application_approved" : "application_rejected";
        var subjectKey = approve ? "Governance_Email_ApplicationApproved_Subject" : "Governance_Email_ApplicationRejected_Subject";

        await _emailService.Received().SendAsync(
            Arg.Is<EmailMessage>(m => m.TemplateName == templateName
                && m.RecipientEmail == "alice@test.com"
                && m.RecipientName == "Alice"
                && m.Subject == subjectKey + "#" + expectedCulture),
            Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task ApproveAsync_NullUserEmail_ResolvesRecipientFromUserEmails()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        await SeedBoardVoteAsync(app.Id);
        var user = new User
        {
            Id = userId,
            DisplayName = "Bob",
            // UserInfo.BurnerName reads User.BurnerName, so it is seeded there.
            BurnerName = "Bob",
            UserName = "bob",
            Email = null,
            PreferredLanguage = "en",
        };
        user.UserEmails.Add(new UserEmail
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Email = "bob.notify@test.com",
            IsVerified = true,
            IsPrimary = true,
        });
        _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>()).Returns(UserInfoFixtures.FromUser(user));

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        await _emailService.Received().SendAsync(
            Arg.Is<EmailMessage>(m => m.TemplateName == "application_approved"
                && m.RecipientEmail == "bob.notify@test.com"
                && m.RecipientName == "Bob"),
            Arg.Any<CancellationToken>());
        await _emailService.DidNotReceive().SendAsync(
            Arg.Is<EmailMessage>(m => m.RecipientEmail == string.Empty),
            Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task ApproveAsync_SkipsEmailWhenNoNotificationTargetResolved()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        await SeedBoardVoteAsync(app.Id);
        var user = new User
        {
            Id = userId,
            DisplayName = "Carol",
            // UserInfo.BurnerName reads User.BurnerName, so it is seeded there.
            BurnerName = "Carol",
            UserName = "carol",
            Email = null,
            PreferredLanguage = "en",
        };
        _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
            .Returns(UserInfo.Create(user, [], [], null));

        await AsAdmin(Guid.NewGuid()).ApproveAsync(app.Id, null, new LocalDate(2026, 3, 1));

        await _emailService.DidNotReceive().SendAsync(
            Arg.Is<EmailMessage>(m => m.TemplateName == "application_approved"),
            Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task RejectAsync_SubmittedApplication_SetsRejected()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedBoardVoteAsync(app.Id);

        var result = await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "Not ready", new LocalDate(2026, 3, 1));

        result.Success.Should().BeTrue();
        ClearAllTrackers();
        var updated = await _governanceDb.Applications.FirstAsync(a => a.Id == app.Id);
        updated.Status.Should().Be(ApplicationStatus.Rejected);
        updated.DecisionNote.Should().Be("Not ready");
    }

    [HumansFact]
    public async Task Reject_SubmittedApplication_IsAudited()
    {
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var reviewerId = Guid.NewGuid();
        await SeedBoardVoteAsync(application.Id);

        await AsAdmin(reviewerId).RejectAsync(application.Id, "Not ready", new LocalDate(2026, 3, 1));

        await _auditLog.Received(1).LogAsync(
            GovernanceAuditActions.TierApplicationRejected,
            GovernanceAuditSubjectTypes.Application,
            application.Id,
            "Colaborador application rejected",
            reviewerId);
    }

    [HumansFact]
    public async Task RejectAsync_DeletesBoardVotes()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        _governanceDb.BoardVotes.Add(new BoardVote
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            BoardMemberUserId = Guid.NewGuid(),
            Vote = VoteChoice.No,
            VotedAt = _clock.GetCurrentInstant(),
        });
        await SaveAllAsync();

        await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "reason", new LocalDate(2026, 3, 1));

        var votes = await _governanceDb.BoardVotes.Where(v => v.ApplicationId == app.Id).ToListAsync();
        votes.Should().BeEmpty();
    }

    [HumansFact]
    public async Task RejectAsync_DoesNotUpdateProfileTier()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId, MembershipTier.Asociado);
        await SeedBoardVoteAsync(app.Id);

        await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "reason", new LocalDate(2026, 3, 1));

        (await _governanceDb.MembershipTiers.AnyAsync()).Should().BeFalse();
    }

    [HumansFact]
    public async Task RejectAsync_DoesNotSyncTeams()
    {
        await SeedBodyGroupsAsync();
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedBoardVoteAsync(app.Id);

        await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "reason", new LocalDate(2026, 3, 1));

        _groupSync.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task RejectAsync_NotSubmitted_ReturnsError()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        app.Withdraw(_clock);
        await SaveAllAsync();

        var result = await AsAdmin(Guid.NewGuid()).RejectAsync(app.Id, "reason", new LocalDate(2026, 3, 1));

        result.Success.Should().BeFalse();
        result.ErrorKey.Should().Be("NotSubmitted");
    }

    [HumansFact]
    public async Task CastBoardVote_EvictsOnlyTheVotersBadge()
    {
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var voterId = Guid.NewGuid();
        var otherBoardMemberId = Guid.NewGuid();
        PrimeVotingBadges(voterId, otherBoardMemberId);

        (await AsBoard(voterId).CastBoardVoteAsync(application.Id, VoteChoice.Yay, null)).Success.Should().BeTrue();

        VotingBadgeCached(voterId).Should().BeFalse();
        VotingBadgeCached(otherBoardMemberId).Should().BeTrue();
    }

    [HumansFact]
    public async Task CastBoardVoteAsync_ExistingVote_IsReplacedNotDuplicated()
    {
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var boardMemberId = Guid.NewGuid();

        (await AsBoard(boardMemberId).CastBoardVoteAsync(application.Id, VoteChoice.Yay, "initial")).Success.Should().BeTrue();
        var firstVote = await _governanceDb.BoardVotes.SingleAsync(
            vote => vote.ApplicationId == application.Id && vote.BoardMemberUserId == boardMemberId);
        _clock.AdvanceHours(1);

        (await AsBoard(boardMemberId).CastBoardVoteAsync(application.Id, VoteChoice.No, "changed")).Success.Should().BeTrue();

        ClearAllTrackers();
        var votes = await _governanceDb.BoardVotes
            .Where(vote => vote.ApplicationId == application.Id && vote.BoardMemberUserId == boardMemberId)
            .ToListAsync();
        votes.Should().ContainSingle();
        votes[0].Id.Should().Be(firstVote.Id);
        votes[0].Vote.Should().Be(VoteChoice.No);
        votes[0].Note.Should().Be("changed");
        votes[0].VotedAt.Should().Be(Instant.FromUtc(2026, 3, 1, 12, 0));
        votes[0].UpdatedAt.Should().Be(_clock.GetCurrentInstant());
    }

    [HumansTheory]
    [InlineData(4000, true)]
    [InlineData(4001, false)]
    public async Task CastBoardVoteAsync_NoteOverLimit_KeepsExistingVote(int length, bool accepted)
    {
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var boardMemberId = Guid.NewGuid();
        await AsBoard(boardMemberId).CastBoardVoteAsync(application.Id, VoteChoice.Yay, "initial");
        var note = new string('x', length);

        var result = await AsBoard(boardMemberId).CastBoardVoteAsync(application.Id, VoteChoice.No, note);

        result.Success.Should().Be(accepted);
        result.ErrorKey.Should().Be(accepted ? null : "NoteTooLong");
        ClearAllTrackers();
        var stored = await _governanceDb.BoardVotes.SingleAsync(vote => vote.ApplicationId == application.Id);
        stored.Vote.Should().Be(accepted ? VoteChoice.No : VoteChoice.Yay);
        stored.Note.Should().Be(accepted ? note : "initial");
    }

    [HumansTheory]
    [InlineData(true, 4000)]
    [InlineData(false, 4000)]
    [InlineData(true, 4001)]
    [InlineData(false, 4001)]
    public async Task Finalize_NoteOverLimit_ChangesNothing(bool approve, int length)
    {
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedBoardVoteAsync(application.Id);
        var note = new string('x', length);

        var result = approve
            ? await AsAdmin(Guid.NewGuid()).ApproveAsync(application.Id, note, new LocalDate(2026, 3, 1))
            : await AsAdmin(Guid.NewGuid()).RejectAsync(application.Id, note, new LocalDate(2026, 3, 1));

        var accepted = length <= 4000;
        result.Success.Should().Be(accepted);
        result.ErrorKey.Should().Be(accepted ? null : "DecisionNoteTooLong");
        ClearAllTrackers();
        var stored = await _governanceDb.Applications.SingleAsync(app => app.Id == application.Id);
        stored.Status.Should().Be(accepted
            ? approve ? ApplicationStatus.Approved : ApplicationStatus.Rejected
            : ApplicationStatus.Submitted);
        stored.DecisionNote.Should().Be(accepted ? note : null);
        (await _governanceDb.BoardVotes.CountAsync(vote => vote.ApplicationId == application.Id)).Should().Be(accepted ? 0 : 1);
        if (!accepted)
        {
            _auditLog.ReceivedCalls().Should().BeEmpty();
            _emailService.ReceivedCalls().Should().BeEmpty();
            (await _governanceDb.MembershipTiers.AnyAsync()).Should().BeFalse();
        }
    }

    [HumansFact]
    public async Task GetUserApplicationsAsync_ReturnsAllStatusesForUser()
    {
        var userId = Guid.NewGuid();
        var app1 = new MemberApplication
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MembershipTier = MembershipTier.Colaborador,
            Motivation = "M1",
            SubmittedAt = _clock.GetCurrentInstant() - Duration.FromDays(2),
            UpdatedAt = _clock.GetCurrentInstant(),
        };
        var app2 = new MemberApplication
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MembershipTier = MembershipTier.Asociado,
            Motivation = "M2",
            SubmittedAt = _clock.GetCurrentInstant() - Duration.FromDays(1),
            UpdatedAt = _clock.GetCurrentInstant(),
        };
        var app3 = new MemberApplication
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MembershipTier = MembershipTier.Colaborador,
            Motivation = "M3",
            SubmittedAt = _clock.GetCurrentInstant(),
            UpdatedAt = _clock.GetCurrentInstant(),
        };
        await _governanceDb.Applications.AddRangeAsync(app1, app2, app3);
        app1.Approve(Guid.NewGuid(), "ok", _clock);
        app2.Withdraw(_clock);
        await SaveAllAsync();

        var result = await _service.GetUserApplicationsAsync(userId);

        // Display ordering (SubmittedAt desc) lives in the controller; the service returns
        // the user's applications in any order.
        result.Should().HaveCount(3);
        result.Select(a => a.Id).Should().BeEquivalentTo([app1.Id, app2.Id, app3.Id]);
    }

    [HumansFact]
    public async Task GetUserApplicationsAsync_ExcludesOtherUsers()
    {
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();
        var application = await SeedSubmittedApplicationAsync(userA);
        await SeedSubmittedApplicationAsync(userB);

        var result = await _service.GetUserApplicationsAsync(userA);

        result.Should().HaveCount(1);
        result[0].Id.Should().Be(application.Id);
    }

    [HumansFact]
    public async Task GetUserApplicationsAsync_EmptyForNoApps()
    {
        var result = await _service.GetUserApplicationsAsync(Guid.NewGuid());

        result.Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetBoardVotingDetail_NameLookupDown_StillReturnsVotes()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var voterId = Guid.NewGuid();
        var votedAt = _clock.GetCurrentInstant();
        _governanceDb.BoardVotes.Add(new BoardVote
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            BoardMemberUserId = voterId,
            Vote = VoteChoice.Yay,
            Note = "Support",
            VotedAt = votedAt,
        });
        await SaveAllAsync();
        ClearAllTrackers();
        _userService.GetUserInfosAsync(
                Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_ => ValueTask.FromException<IReadOnlyDictionary<Guid, UserInfo>>(
                new IOException("Unused voter name lookup failed")));

        var detail = await AsBoard().GetBoardVotingDetailAsync(
            app.Id);

        detail.Should().NotBeNull();
        detail.ApplicationId.Should().Be(app.Id);
        var vote = detail.Votes.Should().ContainSingle().Subject;
        vote.BoardMemberUserId.Should().Be(voterId);
        vote.Vote.Should().Be(VoteChoice.Yay);
        vote.Note.Should().Be("Support");
        vote.VotedAt.Should().Be(votedAt);
    }

    [HumansTheory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public async Task BoardDecisions_RequireExplicitValidBoundChoices(bool finalize, bool malformed, bool valid)
    {
        var viewerId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        _governanceDb.BoardVotes.Add(new BoardVote
        {
            Id = Guid.NewGuid(),
            ApplicationId = app.Id,
            BoardMemberUserId = viewerId,
            Vote = VoteChoice.Maybe,
            VotedAt = _clock.GetCurrentInstant(),
        });
        await SaveAllAsync();
        ClearAllTrackers();
        _userService.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(call =>
            new ValueTask<UserInfo?>(UserInfoFixtures.FromUser(new User
            {
                Id = call.Arg<Guid>(),
                DisplayName = "Human",
            }).WithEmail("human@example.com")));
        var registrations = new ServiceCollection().AddLogging();
        registrations.AddControllers();
        using var services = registrations.BuildServiceProvider();
        var http = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, viewerId.ToString())], "Test")),
        };
        var localizer = Substitute.For<IStringLocalizer<GovernanceResource>>().AddFormatting();
        localizer[Arg.Any<string>()].Returns(call => new LocalizedString(call.Arg<string>(), call.Arg<string>()));
        var controller = new GovernanceBoardVotingController(_userService, _service,
            NullLogger<GovernanceBoardVotingController>.Instance, localizer)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            Url = Substitute.For<IUrlHelper>(),
            TempData = new TempDataDictionary(http, Substitute.For<ITempDataProvider>()),
        };
        var method = typeof(GovernanceBoardVotingController).GetMethod(finalize ? "Finalize" : "Vote")!;
        var parameter = method.GetParameters()[finalize ? 0 : 1];
        var metadata = ((ModelMetadataProvider)services.GetRequiredService<IModelMetadataProvider>())
            .GetMetadataForParameter(parameter);
        var descriptor = new ControllerParameterDescriptor
        {
            Name = parameter.Name!,
            ParameterType = parameter.ParameterType,
            ParameterInfo = parameter,
        };
        var binder = services.GetRequiredService<IModelBinderFactory>().CreateBinder(new ModelBinderFactoryContext
        {
            Metadata = metadata,
            CacheToken = parameter,
        });
        var values = new Dictionary<string, StringValues>(StringComparer.Ordinal)
        {
            ["ApplicationId"] = app.Id.ToString(),
            ["BoardMeetingDate"] = "2026-03-01",
            ["DecisionNote"] = "Not a fit this cycle",
        };
        if (valid) values[finalize ? "Approved" : "vote"] = finalize ? "false" : "0";
        else if (malformed) values[finalize ? "Approved" : "vote"] = "not-a-choice";
        var bound = await services.GetRequiredService<ParameterBinder>().BindModelAsync(
            controller.ControllerContext, binder,
            new FormValueProvider(BindingSource.Form, new FormCollection(values), CultureInfo.InvariantCulture),
            descriptor, metadata, value: null);
        if (finalize) _caller.AsAdmin(viewerId);
        else _caller.AsBoard(viewerId);
        var result = finalize
            ? await controller.Finalize((BoardVotingFinalizeModel)bound.Model!)
            : await controller.Vote(app.Id, bound.IsModelSet ? (VoteChoice)bound.Model! : default, null);

        if (valid) result.Should().BeOfType<RedirectToActionResult>();
        else result.Should().BeOfType<BadRequestObjectResult>();
        await using var stored = await _governanceDbFactory.CreateDbContextAsync();
        (await stored.Applications.SingleAsync(a => a.Id == app.Id))
            .Status.Should().Be(finalize && valid ? ApplicationStatus.Rejected : ApplicationStatus.Submitted);
        if (finalize && valid)
            (await stored.BoardVotes.CountAsync(v => v.ApplicationId == app.Id)).Should().Be(0);
        else
            (await stored.BoardVotes.SingleAsync(v => v.ApplicationId == app.Id))
                .Vote.Should().Be(valid ? VoteChoice.Yay : VoteChoice.Maybe);
        if (!valid)
        {
            _auditLog.ReceivedCalls().Should().BeEmpty();
            _emailService.ReceivedCalls().Should().BeEmpty();
        }
    }

    [HumansTheory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    public async Task ApplicationIndex_ColaboradorPromptRequiresAnActiveTerm(int expiryOffset, bool expectedPrompt)
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        app.MembershipTier = MembershipTier.Colaborador;
        app.Approve(Guid.NewGuid(), null, _clock);
        app.TermExpiresAt = _clock.GetCurrentInstant().InUtc().Date.PlusDays(expiryOffset);
        await SaveAllAsync();
        _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<UserInfo?>(UserInfoFixtures.FromUser(new User { Id = userId })));
        var controller = new GovernanceApplicationsController(_service, CreateTierService(), _userService,
            Substitute.For<IStringLocalizer<GovernanceResource>>().AddFormatting(), NullLogger<GovernanceApplicationsController>.Instance, _clock)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Test")),
                },
            },
        };

        _caller.AsMember(userId);
        var result = (await controller.Index()).Should().BeOfType<ViewResult>().Subject;
        result.Model.Should().BeOfType<ApplicationIndexViewModel>().Subject
            .IsApprovedColaborador.Should().Be(expectedPrompt);
    }

    [HumansTheory]
    [InlineData(-1, MembershipTier.Colaborador)]
    [InlineData(0, MembershipTier.Asociado)]
    public async Task ApplicationCreate_AsociadoDefaultRequiresAnActiveColaboradorTerm(int expiryOffset, MembershipTier expectedDefault)
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        app.MembershipTier = MembershipTier.Colaborador;
        app.Approve(Guid.NewGuid(), null, _clock);
        app.TermExpiresAt = _clock.GetCurrentInstant().InUtc().Date.PlusDays(expiryOffset);
        await SaveAllAsync();
        _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<UserInfo?>(UserInfoFixtures.FromUser(new User { Id = userId })));
        var controller = new GovernanceApplicationsController(_service, CreateTierService(), _userService,
            Substitute.For<IStringLocalizer<GovernanceResource>>().AddFormatting(), NullLogger<GovernanceApplicationsController>.Instance, _clock)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Test")),
                },
            },
        };

        _caller.AsMember(userId);
        var result = (await controller.Create()).Should().BeOfType<ViewResult>().Subject;
        result.Model.Should().BeOfType<ApplicationCreateViewModel>().Subject
            .MembershipTier.Should().Be(expectedDefault);
    }

    [HumansFact]
    public async Task GetUserApplicationDetail_DecidedApplication_NamesActorsById()
    {
        var userId = Guid.NewGuid();
        var reviewerId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        app.Approve(reviewerId, "Good", _clock);
        await SaveAllAsync();

        var result = await AsMember(userId).GetUserApplicationDetailAsync(app.Id);

        result.Should().NotBeNull();
        result.ReviewedByUserId.Should().Be(reviewerId);
        result.History.Select(row => row.ChangedByUserId).Should().Equal(userId, reviewerId);
        await _userService.DidNotReceive().GetUserInfosAsync(
            Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>());
    }

    [HumansFact]
    public async Task GetUserApplicationDetailAsync_WrongUser_ReturnsNull()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());

        var result = await AsMember(Guid.NewGuid()).GetUserApplicationDetailAsync(app.Id);

        result.Should().BeNull();
    }

    [HumansFact]
    public async Task GetUserApplicationDetailAsync_NonExistent_ReturnsNull()
    {
        var result = await AsMember(Guid.NewGuid()).GetUserApplicationDetailAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplicationDetails_HistoryFromRow_NewestFirst(bool admin)
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId);
        _clock.Advance(Duration.FromDays(1));
        app.Withdraw(_clock);
        var now = _clock.GetCurrentInstant();
        await SaveAllAsync();

        var result = await AsMember(userId).GetUserApplicationDetailAsync(app.Id);

        result.Should().NotBeNull();
        result.History.Select(row => row.Status).Should().Equal(ApplicationStatus.Submitted, ApplicationStatus.Withdrawn);
        result.History.Should().OnlyContain(row => row.ChangedByUserId == userId);
        _userService.GetUserInfoAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new ValueTask<UserInfo?>(UserInfoFixtures.FromUser(new User { Id = userId })));
        var controller = new GovernanceApplicationsController(_service, CreateTierService(), _userService,
            Substitute.For<IStringLocalizer<GovernanceResource>>().AddFormatting(), NullLogger<GovernanceApplicationsController>.Instance, _clock)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([
                        new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Test")),
                },
            },
        };
        if (admin) _caller.AsBoard(userId);
        var page = (admin ? await controller.AdminDetail(app.Id) : await controller.Details(app.Id))
            .Should().BeOfType<ViewResult>().Which;
        var history = admin
            ? page.Model.Should().BeOfType<AdminApplicationDetailViewModel>().Which.History
            : page.Model.Should().BeOfType<ApplicationDetailViewModel>().Which.History;
        history.Select(row => row.ChangedAt.ToDateTimeUtc()).Should().Equal(now.ToDateTimeUtc(), app.SubmittedAt.ToDateTimeUtc());
    }

    [HumansTheory]
    [InlineData(5, "", 5, "")]
    [InlineData(110, "", 100, "...")]
    [InlineData(99, "😀 tail", 99, "...")]
    [InlineData(98, "😀 tail", 98, "😀...")]
    public async Task Admin_LongMotivation_PreviewKeepsWholeCharacters(
        int prefixLength, string suffix, int expectedPrefixLength, string expectedSuffix)
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var motivation = new string('x', prefixLength) + suffix;
        app.Motivation = motivation;
        await SaveAllAsync();
        var controller = new GovernanceApplicationsController(_service, CreateTierService(), _userService,
            Substitute.For<IStringLocalizer<GovernanceResource>>().AddFormatting(), NullLogger<GovernanceApplicationsController>.Instance, _clock)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        _caller.AsBoard();
        var result = (await controller.Admin(null, null, null)).Should().BeOfType<ViewResult>().Subject;
        var model = result.Model.Should().BeOfType<AdminApplicationListViewModel>().Subject;
        model.Applications.Should().ContainSingle().Which.MotivationPreview.Should()
            .Be(new string('x', expectedPrefixLength) + expectedSuffix);
        (await _governanceDb.Applications.AsNoTracking().SingleAsync())
            .Motivation.Should().Be(motivation);
    }

    // These two are the service's own behaviour, not the repository's: the admin form posts
    // the filters as strings and this layer is where they become enums. The null/int
    // pass-through cases are covered by ApplicationRepositoryTests over the same query.
    [HumansFact]
    public async Task GetFilteredApplicationsAsync_ParsesTheStatusFilterString()
    {
        await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var approvedApp = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        approvedApp.Approve(Guid.NewGuid(), "ok", _clock);
        await SaveAllAsync();

        var (items, totalCount) = await AsBoard().GetFilteredApplicationsAsync("Approved", null, null, 1, 10);

        totalCount.Should().Be(1);
        items.Should().HaveCount(1);
        items[0].Id.Should().Be(approvedApp.Id);
        items[0].Status.Should().Be(ApplicationStatus.Approved);
    }

    [HumansFact]
    public async Task GetFilteredApplicationsAsync_ParsesTheTierFilterString()
    {
        await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await SeedSubmittedApplicationAsync(Guid.NewGuid(), MembershipTier.Asociado);

        var (items, totalCount) = await AsBoard().GetFilteredApplicationsAsync(null, "Asociado", null, 1, 10);

        totalCount.Should().Be(1);
        items[0].MembershipTier.Should().Be(MembershipTier.Asociado);
    }

    [HumansFact]
    public async Task GetFilteredApplicationsAsync_StitchesApplicantInfo()
    {
        var userId = Guid.NewGuid();
        await SeedSubmittedApplicationAsync(userId);
        var user = new User
        {
            Id = userId,
            DisplayName = "Applicant",
            // UserInfo.BurnerName reads User.BurnerName, so it is seeded there.
            BurnerName = "Applicant",
            UserName = "a@t.com",
        };
        _userService.GetUserInfosAsync(
            Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(userId)),
            Arg.Any<CancellationToken>())
            .Returns(new ValueTask<IReadOnlyDictionary<Guid, UserInfo>>(
                new Dictionary<Guid, UserInfo> { [userId] = UserInfoFixtures.FromUser(user).WithEmail("a@t.com") }));

        var (items, _) = await AsBoard().GetFilteredApplicationsAsync(null, null, null, 1, 10);

        items.Should().HaveCount(1);
        items[0].UserId.Should().Be(userId);
        items[0].UserEmail.Should().Be("a@t.com");
    }

    [HumansFact]
    public async Task GetApplicationDetailAsync_ReturnsStitchedAdminDetailDto()
    {
        var applicantId = Guid.NewGuid();
        var reviewerId = Guid.NewGuid();
        var applicant = new User
        {
            Id = applicantId,
            DisplayName = "Applicant",
            // UserInfo.BurnerName reads User.BurnerName, so it is seeded there.
            BurnerName = "Applicant",
            UserName = "a@t.com",
        };
        _userService.GetUserInfoAsync(applicantId, Arg.Any<CancellationToken>())
            .Returns(UserInfoFixtures.FromUser(applicant).WithEmail("a@t.com"));

        var app = await SeedSubmittedApplicationAsync(applicantId);
        app.Approve(reviewerId, "Looks good", _clock);
        await SaveAllAsync();

        var result = await AsBoard().GetApplicationDetailAsync(app.Id);

        result.Should().NotBeNull();
        result.UserId.Should().Be(applicantId);
        result.UserEmail.Should().Be("a@t.com");
        result.ReviewedByUserId.Should().Be(reviewerId);
        result.History.Should().NotBeEmpty();
    }

    [HumansFact]
    public async Task GetApplicationDetailAsync_NonExistent_ReturnsNull()
    {
        var result = await AsBoard().GetApplicationDetailAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    [HumansFact]
    public async Task GetApplicationDetailAsync_NoOwnershipFilter()
    {
        var userId = Guid.NewGuid();
        var app = await SeedSubmittedApplicationAsync(userId, MembershipTier.Asociado);

        var result = await AsBoard().GetApplicationDetailAsync(app.Id);

        result.Should().NotBeNull();
        result.Id.Should().Be(app.Id);
        result.UserId.Should().Be(userId);
    }

    // Finalize (Approve/Reject) requires at least one board vote (NoVotes guard).
    private async Task SeedBoardVoteAsync(Guid applicationId)
    {
        _governanceDb.BoardVotes.Add(new BoardVote
        {
            Id = Guid.NewGuid(),
            ApplicationId = applicationId,
            BoardMemberUserId = Guid.NewGuid(),
            Vote = VoteChoice.Yay,
            VotedAt = _clock.GetCurrentInstant(),
        });
        await SaveAllAsync();
    }

    [HumansTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ContributeForUser_OwnApplication_IncludesLifecycleTimes(bool reminderSent)
    {
        var userId = Guid.NewGuid();
        var application = await SeedSubmittedApplicationAsync(userId);
        application.UpdatedAt = Instant.FromUtc(2026, 10, 2, 23, 30);
        application.RenewalReminderSentAt = reminderSent ? Instant.FromUtc(2026, 10, 3, 8, 15) : null;
        var otherApplication = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        otherApplication.Motivation = "Another member's application";
        await SaveAllAsync();

        var slices = await _service.ContributeForUserAsync(userId, CancellationToken.None);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(
            slices.Single(slice => string.Equals(slice.SectionName, ApplicationDecisionService.Applications, StringComparison.Ordinal)).Data));
        var row = json.RootElement.EnumerateArray().Should().ContainSingle().Subject;

        row.GetProperty("Motivation").GetString().Should().Be(application.Motivation);
        row.GetProperty("SubmittedAt").GetString().Should().NotBeNullOrEmpty();
        row.GetProperty("UpdatedAt").GetString().Should().Be("2026-10-02T23:30:00Z");
        row.GetProperty("RenewalReminderSentAt").GetString()
            .Should().Be(reminderSent ? "2026-10-03T08:15:00Z" : null);
    }

    [HumansFact]
    public async Task ContributeForUserAsync_DecidedApplication_IncludesDecisionNote()
    {
        var userId = Guid.NewGuid();
        var application = await SeedSubmittedApplicationAsync(userId);
        application.Reject(Guid.NewGuid(), "Not yet", _clock);
        await SaveAllAsync();

        var slices = await _service.ContributeForUserAsync(userId, CancellationToken.None);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(
            slices.Single(slice => string.Equals(slice.SectionName, ApplicationDecisionService.Applications, StringComparison.Ordinal)).Data));

        json.RootElement.EnumerateArray().Should().ContainSingle()
            .Which.GetProperty("DecisionNote").GetString().Should().Be("Not yet");
    }

    [HumansFact]
    public async Task ContributeForIdentityChainAsync_BoardMember_ExportsVotesWithoutNotes()
    {
        var member = Guid.NewGuid();
        var archived = Guid.NewGuid();
        var application = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var other = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        await _governanceDb.BoardVotes.AddRangeAsync(
            VoteBy(member, application, VoteChoice.No, hour: 10), VoteBy(archived, other, VoteChoice.Maybe, hour: 11),
            VoteBy(Guid.NewGuid(), application, VoteChoice.Yay, hour: 12));
        await SaveAllAsync();

        var slices = await _service.ContributeForIdentityChainAsync(member, [member, archived], CancellationToken.None);

        // The note is about the applicant, and which application it was says who that is.
        JsonSerializer.Serialize(slices.Should().ContainSingle().Subject).Should().Be(
            """{"SectionName":"BoardVotes","Data":[{"Vote":"No","VotedAt":"2026-10-02T10:00:00Z","UpdatedAt":null},{"Vote":"Maybe","VotedAt":"2026-10-02T11:00:00Z","UpdatedAt":null}]}""");

        static BoardVote VoteBy(Guid voterId, MemberApplication on, VoteChoice vote, int hour) => new()
        {
            Id = Guid.NewGuid(),
            ApplicationId = on.Id,
            BoardMemberUserId = voterId,
            Vote = vote,
            Note = "About the applicant",
            VotedAt = Instant.FromUtc(2026, 10, 2, hour, 0),
        };
    }

    private async Task<MemberApplication> SeedSubmittedApplicationAsync(
        Guid userId,
        MembershipTier tier = MembershipTier.Colaborador)
    {
        var app = new MemberApplication
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MembershipTier = tier,
            Motivation = "Motivation",
            SubmittedAt = _clock.GetCurrentInstant(),
            UpdatedAt = _clock.GetCurrentInstant(),
        };
        _governanceDb.Applications.Add(app);
        await SaveAllAsync();
        return app;
    }

    [HumansFact]
    public async Task Decisions_CallerIsNotAdmin_AreDenied()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        var meeting = new LocalDate(2026, 3, 1);
        Action[] callers =
        [
            () => _caller.AsMember(),
            () => _caller.AsBoard(),
            () => _caller.Context.AsSystem("job"),
            () => _caller.Context.AsNobody(),
        ];

        foreach (var signIn in callers)
        {
            signIn();
            await FluentActions.Awaiting(() => _service.ApproveAsync(app.Id, null, meeting)).Should().ThrowAsync<AccessDeniedException>();
            await FluentActions.Awaiting(() => _service.RejectAsync(app.Id, "reason", meeting)).Should().ThrowAsync<AccessDeniedException>();
        }

        ClearAllTrackers();
        (await _governanceDb.Applications.SingleAsync()).Status.Should().Be(ApplicationStatus.Submitted);
        _auditLog.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task CastBoardVote_CallerIsAdminOffBoard_IsDenied()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());

        foreach (var signIn in new Action[] { () => _caller.AsAdmin(), () => _caller.AsMember(), () => _caller.Context.AsNobody() })
        {
            signIn();
            await FluentActions.Awaiting(() => _service.CastBoardVoteAsync(app.Id, VoteChoice.Yay, null))
                .Should().ThrowAsync<AccessDeniedException>();
        }

        (await _governanceDb.BoardVotes.AnyAsync()).Should().BeFalse();
    }

    [HumansFact]
    public async Task AdminReads_CallerIsMember_AreDenied()
    {
        var app = await SeedSubmittedApplicationAsync(Guid.NewGuid());
        _caller.AsMember(app.UserId);

        await FluentActions.Awaiting(() => _service.GetApplicationDetailAsync(app.Id)).Should().ThrowAsync<AccessDeniedException>();
        await FluentActions.Awaiting(() => _service.GetBoardVotingDetailAsync(app.Id)).Should().ThrowAsync<AccessDeniedException>();
        await FluentActions.Awaiting(() => _service.GetFilteredApplicationsAsync(null, null, null, 1, 10)).Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansFact]
    public async Task SubmitAsync_NobodySignedIn_IsDenied()
    {
        await FluentActions.Awaiting(() => _service.SubmitAsync(MembershipTier.Colaborador, ValidMotivation, null, null, null, Criteria, "en"))
            .Should().ThrowAsync<AccessDeniedException>();

        (await _governanceDb.Applications.AnyAsync()).Should().BeFalse();
    }
}
