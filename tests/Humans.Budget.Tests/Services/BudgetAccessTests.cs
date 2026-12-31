using AwesomeAssertions;
using Humans.Audit.Contracts;
using Humans.Auth.Contracts;
using Humans.Budget.Contracts;
using Humans.Budget.Data;
using Humans.Budget.Domain;
using Humans.Finance.Contracts;
using Humans.Settings.Contracts;
using Humans.Base.Authorization;
using Humans.Permissions.Contracts;
using Humans.Teams.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime.Testing;
using NSubstitute;
using Xunit;
using BudgetServiceImpl = Humans.Budget.Services.BudgetService;

namespace Humans.Budget.Tests.Services;

public sealed class BudgetAccessTests
{
    private static readonly Guid EditorTeamId = Guid.NewGuid();
    private static readonly Guid OtherTeamId = Guid.NewGuid();

    private readonly FakeCurrentUserContext _caller = new();
    private readonly ISystemRoleService _roles = Substitute.For<ISystemRoleService>();
    private readonly IPermissionService _permissions = Substitute.For<IPermissionService>();
    private readonly BudgetServiceImpl _service;

    public BudgetAccessTests()
    {
        _service = new BudgetServiceImpl(Substitute.For<IBudgetRepository>(), Substitute.For<IAuditLogService>(),
            Substitute.For<ITeamService>(),
            _caller, _roles, _permissions, Substitute.For<ISettingsService>(), new FakeClock(default), NullLogger<BudgetServiceImpl>.Instance);
    }

    public static TheoryData<string, string, bool, bool, bool, bool, bool> EditCases => new()
    {
        { "admin", "other", false, false, false, true, true },
        { "admin", "other", true, false, false, true, true },
        { "finance-admin", "other", false, false, true, true, true },
        { "finance-admin", "none", false, false, false, true, true },
        { "editor", "editor", false, false, false, true, true },
        { "editor", "other", false, false, false, true, false },
        { "editor", "editor", true, false, false, true, false },
        { "editor", "editor", false, true, false, true, false },
        { "editor", "editor", false, false, true, true, false },
        { "editor", "none", false, false, false, true, false },
        { "editor", "editor", false, false, false, false, true },
        { "regular", "editor", false, false, false, true, false },
        { "nobody", "editor", false, false, false, true, false },
        { "system", "editor", false, false, false, true, false },
    };

    [HumansTheory]
    [MemberData(nameof(EditCases))]
    public async Task CanEditCategoryAsync_Caller_MatchesRule(
        string caller, string team, bool restricted, bool archived, bool ticketing, bool hasGroup, bool expected)
    {
        SetCaller(caller);

        var allowed = await _service.CanEditCategoryAsync(Category(team, restricted, archived, ticketing, hasGroup));

        allowed.Should().Be(expected);
    }

    [HumansTheory]
    [InlineData("finance-admin", "none", true, true, true, true)]
    [InlineData("editor", "editor", false, false, false, true)]
    [InlineData("editor", "other", false, true, false, true)]
    [InlineData("editor", "none", false, false, false, true)]
    [InlineData("editor", "editor", true, false, false, false)]
    [InlineData("editor", "editor", false, false, true, false)]
    [InlineData("regular", "editor", false, false, false, false)]
    [InlineData("nobody", "editor", false, false, false, false)]
    public async Task CanViewCategoryAsync_Caller_MatchesRule(
        string caller, string team, bool restricted, bool archived, bool ticketing, bool expected)
    {
        SetCaller(caller);

        var category = Category(team, restricted, archived, ticketing);

        (await _service.CanViewCategoryAsync(category)).Should().Be(expected);

        var year = category.BudgetGroup!.BudgetYear!;
        var group = new BudgetGroupDetail(category.BudgetGroupId, year.Id, category.BudgetGroup.Name,
            0, restricted, false, ticketing, null,
            [new BudgetCategoryDetail(category.Id, category.Name, category.AllocatedAmount,
                category.ExpenditureType, category.TeamId, category.SortOrder, [])]);
        var index = await _service.GetCategoryAccessAsync(
            new BudgetYearDetail(year.Id, "2027", year.Name, year.Status, archived, [group]));
        index[category.Id].Should().Be((expected, await _service.CanEditCategoryAsync(category)));
    }

    [HumansTheory]
    [InlineData("editor")]
    [InlineData("finance-admin")]
    public async Task CanEditCategoryAsync_ClosedYear_DeniesEdit(string caller)
    {
        SetCaller(caller);
        var category = Category("editor");
        var group = category.BudgetGroup!;
        category = category with
        {
            BudgetGroup = group with { BudgetYear = group.BudgetYear! with { Status = BudgetYearStatus.Closed } },
        };

        (await _service.CanViewCategoryAsync(category)).Should().BeTrue();
        (await _service.CanEditCategoryAsync(category)).Should().BeFalse();
    }

    private static readonly Dictionary<string, Func<BudgetServiceImpl, Task>> AdminWrites = new(StringComparer.Ordinal)
    {
        ["create-year"] = s => s.CreateYearAsync(Guid.NewGuid()),
        ["update-year"] = s => s.UpdateYearAsync(Guid.NewGuid(), Guid.NewGuid()),
        ["year-status"] = s => s.UpdateYearStatusAsync(Guid.NewGuid(), BudgetYearStatus.Closed),
        ["archive-year"] = s => s.ArchiveYearAsync(Guid.NewGuid()),
        ["sync-departments"] = s => s.SyncDepartmentsAsync(Guid.NewGuid()),
        ["ticketing-group"] = s => s.EnsureTicketingGroupAsync(Guid.NewGuid()),
        ["ticketing-actuals"] = s => s.SyncTicketingActualsAsync(Guid.NewGuid(), []),
        ["projection"] = s => s.UpdateTicketingProjectionAsync(Guid.NewGuid(), null, null, 0, 0m, 0m, 0, 0m, 0m, 0m),
        ["create-group"] = s => s.CreateGroupAsync(Guid.NewGuid(), "Group", false),
        ["update-group"] = s => s.UpdateGroupAsync(Guid.NewGuid(), "Group", 0, false),
        ["delete-group"] = s => s.DeleteGroupAsync(Guid.NewGuid()),
        ["create-category"] = s => s.CreateCategoryAsync(Guid.NewGuid(), "Category", 0m, ExpenditureType.OpEx),
        ["update-category"] = s => s.UpdateCategoryAsync(Guid.NewGuid(), "Category", 0m, ExpenditureType.OpEx),
        ["delete-category"] = s => s.DeleteCategoryAsync(Guid.NewGuid()),
    };

    public static TheoryData<string> AdminWriteNames => new(AdminWrites.Keys);

    [HumansTheory]
    [MemberData(nameof(AdminWriteNames))]
    public async Task AdminWrite_DepartmentEditor_Throws(string write)
    {
        SetCaller("editor");

        var act = () => AdminWrites[write](_service);

        await act.Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansTheory]
    [InlineData("nobody")]
    [InlineData("system")]
    public async Task CreateYearAsync_NoUser_Throws(string caller)
    {
        SetCaller(caller);

        var act = () => _service.CreateYearAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<AccessDeniedException>();
    }

    [HumansFact]
    public async Task DeleteLineItemAsync_OtherDepartment_Throws()
    {
        SetCaller("editor");
        var lineItemId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();
        var repository = Substitute.For<IBudgetRepository>();
        repository.GetLineItemCategoryIdAsync(lineItemId, Arg.Any<CancellationToken>()).Returns(categoryId);
        repository.GetCategoryByIdAsync(categoryId, Arg.Any<CancellationToken>())
            .Returns(new BudgetCategory { Id = categoryId, TeamId = OtherTeamId, Name = "Other" });
        var service = new BudgetServiceImpl(repository, Substitute.For<IAuditLogService>(),
            Substitute.For<ITeamService>(),
            _caller, _roles, _permissions, Substitute.For<ISettingsService>(), new FakeClock(default), NullLogger<BudgetServiceImpl>.Instance);

        var act = () => service.DeleteLineItemAsync(lineItemId);

        await act.Should().ThrowAsync<AccessDeniedException>();
        await repository.DidNotReceiveWithAnyArgs().DeleteLineItemAsync(default, default!, default);
    }

    private void SetCaller(string kind)
    {
        var userId = Guid.NewGuid();
        switch (kind)
        {
            case "nobody": _caller.AsNobody(); return;
            case "system": _caller.AsSystem("TestJob"); return;
            case "admin": _roles.IsUserAdminAsync(userId, Arg.Any<CancellationToken>()).Returns(true); break;
            case "finance-admin":
                _roles.HasActiveRoleAsync(userId, FinanceRoles.FinanceAdmin, Arg.Any<CancellationToken>()).Returns(true);
                break;
            case "editor":
                _permissions.GetOwnersAsync(BudgetPermissions.Manage, Arg.Any<CancellationToken>())
                    .Returns([new Owner(TeamOwner.Kind, EditorTeamId)]);
                break;
        }
        _caller.AsUser(userId);
    }

    private static BudgetCategorySnapshot Category(
        string team, bool restricted = false, bool archived = false, bool ticketing = false, bool hasGroup = true)
    {
        Guid? teamId = team switch
        {
            "editor" => EditorTeamId,
            "other" => OtherTeamId,
            _ => null,
        };
        var yearId = Guid.NewGuid();
        return new BudgetCategorySnapshot(Guid.NewGuid(), Guid.NewGuid(), "Category", 0m, default, teamId, 0,
            hasGroup
                ? new BudgetCategoryGroupSnapshot(yearId, "Group", restricted, ticketing,
                    new BudgetCategoryYearSnapshot(yearId, "Budget 2026", archived))
                : null,
            []);
    }
}
