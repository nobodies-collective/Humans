using System.Security.Claims;
using Humans.Governance.Controllers;
using Microsoft.AspNetCore.Authorization;
using Humans.Base.Authorization;
using Humans.Governance.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using AwesomeAssertions;
using Humans.Consent.Contracts;
using Humans.Governance.Contracts;
using Humans.Auth.Contracts;
using Humans.Base.Constants;
using Humans.Governance.Data;
using Humans.Governance.Domain;
using Humans.Governance.Services;
using Humans.Governance.Services.Dtos;
using Humans.Users.Contracts;
using Humans.Audit.Contracts;
using Humans.Google.Contracts;
using Humans.Governance.Tests.Infrastructure;
using NodaTime;
using NSubstitute;
using Xunit;

namespace Humans.Governance.Tests.Services;

public sealed class GovernanceIndexServiceTests
{
    private readonly IGovernanceManagement _applications = Substitute.For<IGovernanceManagement>();
    private readonly IApplicationRepository _tierApplications = Substitute.For<IApplicationRepository>();
    private readonly ILegalDocumentService _legalDocuments = Substitute.For<ILegalDocumentService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly TestGovernanceCaller _caller;
    private readonly HashSet<Guid> _inactive = [];
    private readonly GovernanceBodyRepository _bodies = new(new TestDbContextFactory<GovernanceDbContext>(
        TestDbOptions.InMemory<GovernanceDbContext>()));

    public GovernanceIndexServiceTests() => _caller = new TestGovernanceCaller(_users, _roles);

    private GovernanceIndexService CreateService(Guid caller)
    {
        _caller.AsMember(caller);
        return CreateService();
    }

    private GovernanceIndexService CreateService()
    {
        var clock = new NodaTime.Testing.FakeClock(Instant.FromUtc(2026, 10, 17, 12, 0));
        _legalDocuments.GetDocumentContentAsync("statutes", Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, string>(StringComparer.Ordinal));
        _users.GetAllUserInfosAsync(Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<UserInfo>)[]);
        _users.GetUserInfosAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => ValueTask.FromResult<IReadOnlyDictionary<Guid, UserInfo>>(call.Arg<IEnumerable<Guid>>().Distinct()
                .ToDictionary(id => id, id => UserInfo.Create(
                    new User { Id = id, BurnerName = "Member", CreatedAt = clock.GetCurrentInstant() },
                    [], [], _inactive.Contains(id) ? null : UserFixtures.Profile()))));
        return new GovernanceIndexService(_applications, _legalDocuments, _roles, _users, BodyLinks(),
            new GovernanceBodyRosters(_tierApplications, _roles, clock), _caller.Caller);
    }

    private Task StoreLinksAsync(GovernanceBody body, string prefix) =>
        _bodies.ReplaceAsync(new GovernanceBodyLinks
        {
            Body = body,
            GoogleGroupPrefix = prefix,
            Files = [new GovernanceBodyFile { Id = Guid.NewGuid(), Body = body, GoogleId = "f", Name = "Folder",
                ResourceType = GoogleResourceType.DriveFolder, PermissionLevel = DrivePermissionLevel.Viewer, }],
        });

    [HumansTheory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public async Task Body_Links_ShownOnlyToMembersOrBoard(bool isMember, bool boardOrAdmin, bool expected)
    {
        var viewer = Guid.NewGuid();
        _users.GetUserInfoAsync(viewer, Arg.Any<CancellationToken>())
            .Returns(UserInfoFixtures.FromUser(new User { Id = viewer, DisplayName = "Viewer", Email = "viewer@example.com" }));
        _tierApplications.GetActiveApprovedTierUserIdsAsync(MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns(isMember ? [viewer, Guid.NewGuid()] : [Guid.NewGuid()]);
        await StoreLinksAsync(GovernanceBody.Asociados, "asociados");
        var authorization = Substitute.For<IAuthorizationService>();
        authorization.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), PolicyNames.BoardOrAdmin)
            .Returns(boardOrAdmin ? AuthorizationResult.Success() : AuthorizationResult.Failed());

        if (boardOrAdmin) _caller.AsBoard(viewer);
        else _caller.AsMember(viewer);

        var result = await CreateController(viewer, authorization).Body("Asociados");

        var model = result.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<GovernanceBodyViewModel>().Which;
        (model.Links is not null).Should().Be(expected);
        (model.Manage is not null).Should().Be(boardOrAdmin, "only Board and Admin manage a body's links");
        model.MemberIds.Should().HaveCount(isMember ? 2 : 1, "everyone signed in sees the members");
    }

    [HumansFact]
    public async Task BoardMemberSince_IsEarlierOfSeatOrApproval()
    {
        var viewer = Guid.NewGuid();
        var approved = Instant.FromUtc(2026, 9, 12, 0, 0);
        var seated = Instant.FromUtc(2024, 3, 1, 0, 0);
        _applications.GetUserApplicationsAsync(viewer, Arg.Any<CancellationToken>()).Returns([
            new UserApplicationSnapshot(Guid.NewGuid(), ApplicationStatus.Approved, MembershipTier.Asociado,
                approved, approved, new LocalDate(2027, 12, 31))]);
        _tierApplications.GetActiveApprovedTierUserIdsAsync(MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns([viewer]);
        _roles.GetActiveUserIdsInRoleAsync(RoleNames.Board, Arg.Any<CancellationToken>()).Returns([viewer]);
        _roles.GetByUserIdAsync(viewer, Arg.Any<CancellationToken>()).Returns([
            new SystemRoleSummarySnapshot(Guid.NewGuid(), viewer, null, RoleNames.Board, seated, null,
                Guid.NewGuid())]);

        var data = await CreateService(viewer).GetIndexDataAsync();

        data.CurrentTier.Should().Be(MembershipTier.Asociado);
        data.MemberSince.Should().Be(seated);
    }

    [HumansFact]
    public async Task Rosters_OmitInactiveAccounts_ScopedToYourBodies()
    {
        var viewer = Guid.NewGuid();
        var gone = Guid.NewGuid();
        _inactive.Add(gone);
        _applications.GetUserApplicationsAsync(viewer, Arg.Any<CancellationToken>()).Returns([]);
        _tierApplications.GetActiveApprovedTierUserIdsAsync(MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns([viewer, gone]);
        await StoreLinksAsync(GovernanceBody.Asociados, "asociados");
        await StoreLinksAsync(GovernanceBody.Board, "board");

        var data = await CreateService(viewer).GetIndexDataAsync();

        data.AsociadoCount.Should().Be(1);
        data.YourAccess.Select(l => l.Body).Should().Equal(GovernanceBody.Asociados);
    }

    [HumansFact]
    public async Task GetIndexData_TierCounts_UseActiveTerms()
    {
        var userId = Guid.NewGuid();
        _applications.GetUserApplicationsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([]);
        _tierApplications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Colaborador, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns([userId]);
        _tierApplications.GetActiveApprovedTierUserIdsAsync(
                MembershipTier.Asociado, Arg.Any<LocalDate>(), Arg.Any<CancellationToken>())
            .Returns([userId, Guid.NewGuid()]);

        var data = await CreateService(userId).GetIndexDataAsync();

        data.ColaboradorCount.Should().Be(1);
        data.AsociadoCount.Should().Be(2);
        data.IsApprovedColaborador.Should().BeTrue();
    }

    [HumansTheory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public async Task GetIndexData_UnvotedCount_OnlyForBoardMembers(bool onBoard, int expected)
    {
        var userId = Guid.NewGuid();
        _applications.GetUserApplicationsAsync(userId, Arg.Any<CancellationToken>()).Returns([]);
        _applications.GetUnvotedApplicationCountAsync(userId, Arg.Any<CancellationToken>()).Returns(3);
        _roles.GetActiveUserIdsInRoleAsync(RoleNames.Board, Arg.Any<CancellationToken>())
            .Returns(onBoard ? [userId, Guid.NewGuid()] : [Guid.NewGuid()]);

        var data = await CreateService(userId).GetIndexDataAsync();

        data.UnvotedApplicationCount.Should().Be(expected);
        data.BoardMemberIds.Should().HaveCount(onBoard ? 2 : 1);
    }

    [HumansTheory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task GetIndexData_OlderApplicationPending_BlocksApplying(bool pending, bool expected)
    {
        var userId = Guid.NewGuid();
        _applications.GetUserApplicationsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([Approved(null), Approved(null) with { Status = pending ? ApplicationStatus.Submitted : ApplicationStatus.Rejected }]);

        (await CreateService(userId).GetIndexDataAsync()).CanApply.Should().Be(expected);
    }

    private static UserApplicationSnapshot Approved(LocalDate? termExpiresAt) =>
        new(Guid.NewGuid(), ApplicationStatus.Approved, MembershipTier.Colaborador,
            Instant.FromUtc(2026, 3, 1, 12, 0), Instant.FromUtc(2026, 3, 8, 12, 0),
            termExpiresAt);

    [HumansFact]
    public async Task GetIndexData_ApprovedApplication_CarriesStoredExpiry()
    {
        var userId = Guid.NewGuid();
        var stored = new LocalDate(2029, 12, 31);
        _applications.GetUserApplicationsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([Approved(stored)]);

        var data = await CreateService(userId).GetIndexDataAsync();

        data.ApplicationTermExpiresAt.Should().Be(stored);
    }

    [HumansFact]
    public async Task GetIndexDataAsync_NoStoredExpiry_LeavesTermExpiryNull()
    {
        var userId = Guid.NewGuid();
        _applications.GetUserApplicationsAsync(userId, Arg.Any<CancellationToken>())
            .Returns([Approved(null)]);

        var data = await CreateService(userId).GetIndexDataAsync();

        data.ApplicationTermExpiresAt.Should().BeNull();
    }

    private GovernanceBodyLinksService BodyLinks() =>
        new(_bodies, Substitute.For<ITeamResourceService>(), _caller.Caller, Substitute.For<IAuditLogService>(),
            new GovernanceBodySync(_bodies, Substitute.For<IGoogleGroupSync>(), Substitute.For<IGoogleSyncWrite>()),
            Substitute.For<IGoogleGroupSync>(), SystemClock.Instance);

    private GovernanceController CreateController(Guid userId, IAuthorizationService authorization) =>
        new(_users, CreateService(),
            new GovernanceBoardSeats(_roles, Substitute.For<ISystemRoleWrite>(), _caller.Caller, _users, _bodies,
                Substitute.For<IAuditLogService>(),
                new GovernanceBodySync(_bodies, Substitute.For<IGoogleGroupSync>(), Substitute.For<IGoogleSyncWrite>()),
                SystemClock.Instance),
            BodyLinks(),
            Substitute.For<IAssemblyVoteService>(),
            authorization,
            Substitute.For<Microsoft.Extensions.Localization.IStringLocalizer<GovernanceResource>>())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Test")),
                },
            },
        };
}
