using Humans.Users.Contracts;
using System.Security.Claims;
using AwesomeAssertions;
using Humans.Base.Constants;
using Humans.Base.Enums;
using Humans.Permissions.Contracts;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;
using Xunit;

namespace Humans.Camps.Tests.Authorization;

public sealed class CampAuthorizationHandlerTests
{
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ICampService _campService = Substitute.For<ICampService>();
    private readonly IPermissionService _permissions = Substitute.For<IPermissionService>();
    private readonly CampAuthorizationHandler _handler;

    private static readonly Guid LeadCampId = Guid.NewGuid();
    private static readonly Guid OtherCampId = Guid.NewGuid();
    private static readonly Guid LeadCampSeasonId = Guid.NewGuid();
    private static readonly Guid OtherCampSeasonId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid ActiveEventId = Guid.NewGuid();
    private static readonly Guid WorkshopUserId = Guid.NewGuid();

    public CampAuthorizationHandlerTests()
    {
        _users.GetUserInfoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => UserInfo.Create(new User { Id = call.Arg<Guid>() }, [], [], null));
        _handler = new CampAuthorizationHandler(_campService, _users, _permissions);
        _campService.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { ActiveEventSettingsId = ActiveEventId });
        _campService.GetCampsForEventAsync(ActiveEventId, Arg.Any<CancellationToken>())
            .Returns(new List<CampInfo>
            {
                CreateCampInfo("lead"),
                CreateCampInfo("other"),
            });

    }

    [HumansTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task SubmitEvent_MissingAccount_IsDenied(bool accountExists, bool survivorAuthorized)
    {
        var cookieId = survivorAuthorized ? Guid.NewGuid() : WorkshopUserId;
        var survivorId = survivorAuthorized ? WorkshopUserId : Guid.NewGuid();
        _users.GetUserInfoAsync(cookieId, Arg.Any<CancellationToken>()).Returns(accountExists
            ? UserInfo.Create(new User { Id = survivorId }, [], [], null)
            : null);

        var allowed = await EvaluateAsync(CreateUserWithId(cookieId), CreateCampInfo("lead"),
            CampOperationRequirement.SubmitEvent);

        allowed.Should().Be(accountExists && survivorAuthorized);
    }

    [HumansTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Manage_CampManageKey_DecidesOnEveryResourceShape(bool holdsKey)
    {
        _permissions.HasAsync(CampsPermissions.Manage, CampOwner.Of(LeadCampId), Arg.Any<CancellationToken>())
            .Returns(holdsKey);
        var user = CreateUserWithId(Guid.NewGuid());

        (await EvaluateAsync(user, CreateCamp("lead"), CampOperationRequirement.Manage)).Should().Be(holdsKey);
        (await EvaluateAsync(user, CreateCampInfo("lead"), CampOperationRequirement.Manage)).Should().Be(holdsKey);
        (await EvaluateAsync(user, LeadCampId, CampOperationRequirement.Manage)).Should().Be(holdsKey);
    }

    [HumansFact]
    public async Task Manage_KeyHeldOnAnotherCamp_IsDenied()
    {
        _permissions.HasAsync(CampsPermissions.Manage, CampOwner.Of(OtherCampId), Arg.Any<CancellationToken>())
            .Returns(true);

        (await EvaluateAsync(CreateUserWithId(UserId), CreateCampInfo("lead"), CampOperationRequirement.Manage))
            .Should().BeFalse();
    }

    [HumansFact]
    public async Task Manage_CampsAdminClaimWithoutKey_IsDenied() =>
        (await EvaluateAsync(CreateUser("camp-admin", Guid.NewGuid()), CreateCampInfo("lead"),
            CampOperationRequirement.Manage)).Should().BeFalse();

    public static TheoryData<string, string, bool> SubmitEventCases => new()
    {
        { "admin", "other", true },
        { "camp-admin", "other", true },
        { "lead", "lead", true },          // Lead role holder
        { "lead", "other", false },
        { "workshop", "lead", true },      // Workshop role holder for the camp
        { "workshop", "other", false },    // Workshop role holder, but not for THIS camp
        { "regular", "lead", false },      // role holder for a non-Lead/Workshop role
        { "anonymous", "lead", false },
        { "invalid-id", "lead", false },
    };

    [HumansTheory]
    [MemberData(nameof(SubmitEventCases))]
    public async Task SubmitEvent_Scenarios_MatchExpected(
        string userKind,
        string campKind,
        bool expected)
    {
        var regularUserId = Guid.NewGuid();
        var user = CreateUser(userKind, regularUserId);
        var camp = CreateCamp(campKind);
        var campInfo = CreateCampInfo(campKind);
        var campId = camp.Id;

        var result = await EvaluateAsync(user, camp, CampOperationRequirement.SubmitEvent);
        var infoResult = await EvaluateAsync(user, campInfo, CampOperationRequirement.SubmitEvent);
        var idResult = await EvaluateAsync(user, campId, CampOperationRequirement.SubmitEvent);

        result.Should().Be(expected);
        infoResult.Should().Be(expected);
        idResult.Should().Be(expected);
    }

    private async Task<bool> EvaluateAsync(ClaimsPrincipal user, object resource, CampOperationRequirement requirement)
    {
        var context = new AuthorizationHandlerContext([requirement], user, resource);

        await _handler.HandleAsync(context);
        return context.HasSucceeded;
    }

    private static Camp CreateCamp(string kind) =>
        new()
        {
            Id = kind switch
            {
                "lead" => LeadCampId,
                "other" => OtherCampId,
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
            },
        };

    private static CampInfo CreateCampInfo(string kind)
    {
        var isLeadCamp = string.Equals(kind, "lead", StringComparison.Ordinal);
        var campId = kind switch
        {
            "lead" => LeadCampId,
            "other" => OtherCampId,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        return new CampInfo(
            campId,
            Slug: "camp",
            ContactEmail: "camp@example.com",
            ContactPhone: string.Empty,
            IsSwissCamp: false,
            TimesAtNowhere: 0,
            Seasons:
            [
                new CampSeasonInfo(
                    isLeadCamp ? LeadCampSeasonId : OtherCampSeasonId,
                    campId,
                    null,
                    "Camp",
                    string.Empty,
                    string.Empty,
                    [],
                    CampSeasonStatus.Active,
                    YesNoMaybe.Yes,
                    YesNoMaybe.No,
                    AdultPlayspacePolicy.No,
                    MemberCount: 0,
                    SoundZone: null,
                    SpaceRequirement: null,
                    ElectricalGrid: null,
                    EeSlotCount: 0,
                    EeGrantedCount: null,
                    JoinedMemberCount: null)
                {
                    EventSettingsId = ActiveEventId,
                    LeadUserIds = isLeadCamp ? [UserId] : [],
                    WorkshopLeadUserIds = isLeadCamp ? [WorkshopUserId] : [],
                },
            ]);
    }

    private static ClaimsPrincipal CreateUser(string kind, Guid regularUserId) =>
        kind switch
        {
            "admin" => CreateUserWithRoles(RoleNames.Admin),
            "camp-admin" => CreateUserWithRoles(CampsRoles.CampsAdmin),
            "lead" => CreateUserWithId(UserId),
            "workshop" => CreateUserWithId(WorkshopUserId),
            "regular" => CreateUserWithId(regularUserId),
            "anonymous" => new ClaimsPrincipal(new ClaimsIdentity()),
            "invalid-id" => new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "not-a-guid"),
                new Claim(ClaimTypes.Name, "test@example.com"),
            ], "TestAuth")),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

    private static ClaimsPrincipal CreateUserWithRoles(params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Name, "admin@example.com"),
        };
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    private static ClaimsPrincipal CreateUserWithId(Guid userId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, "lead@example.com"),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }
}
