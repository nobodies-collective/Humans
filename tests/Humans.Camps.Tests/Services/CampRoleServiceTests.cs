using Humans.Google.Contracts;
using Humans.Roles.Contracts;
using Microsoft.AspNetCore.Mvc;
using AwesomeAssertions;
using Humans.Users.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NodaTime;
using NSubstitute;
using Humans.Audit.Contracts;

namespace Humans.Camps.Tests.Services;

public sealed class CampRoleServiceTests : CampsTestHarness
{
    private readonly CampRoleService _service;
    private readonly IUserService _userService = Substitute.For<IUserService>();
    private readonly ICampRoleCampAccess _campAccess;
    private readonly Guid _actorUserId = Guid.NewGuid();
    private static readonly CampEventRegistration Event2026 = new(Guid.NewGuid(), "Nowhere 2026", 2026, true);

    public CampRoleServiceTests()
        : base(Instant.FromUtc(2026, 4, 26, 12, 0))
    {
        _campAccess = Substitute.For<ICampRoleCampAccess>();
        _campAccess.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { Events = [Event2026] });

        var repo = new CampRepository(CampsDbFactory);

        _service = new CampRoleService(
            repo, LeadsOver(repo), SeasonRolesOver(repo),
            _campAccess, CampCaller,
            AuditLog,
            Options.Create(new GoogleWorkspaceOptions { Domain = "nobodies.team" }),
            Clock);
    }

    [HumansFact]
    public async Task ListDefinitions_Default_ExcludesDeactivated()
    {
        await SeedDefinitionAsync("Active Role");
        await SeedDefinitionAsync("Old Role", deactivated: true);

        var result = await _service.ListDefinitionsAsync(includeDeactivated: false);

        result.Should().HaveCount(1);
        result[0].Name.Should().Be("Active Role");
    }

    [HumansFact]
    public async Task ListDefinitions_Requested_IncludesDeactivated()
    {
        await SeedDefinitionAsync("Active Role");
        await SeedDefinitionAsync("Old Role", deactivated: true);

        var result = await _service.ListDefinitionsAsync(includeDeactivated: true);

        result.Should().HaveCount(2);
    }

    [HumansFact]
    public async Task GetDefinitionById_Found_ReturnsDefinition()
    {
        var def = await SeedDefinitionAsync("Build Lead");

        var result = await _service.GetDefinitionByIdAsync(def.Id);

        result.Should().NotBeNull();
        result.Name.Should().Be("Build Lead");
    }

    [HumansFact]
    public async Task GetDefinitionById_NotFound_ReturnsNull()
    {
        var result = await _service.GetDefinitionByIdAsync(Guid.NewGuid());

        result.Should().BeNull();
    }

    [HumansFact]
    public async Task CreateDefinition_Valid_PersistsWithAudit()
    {
        var input = new CampRoleDefinitionInput(
            Name: "Sound Lead", Slug: "sound-lead", Description: "Manages sound system",
            SlotCount: 1, MinimumRequired: 0, SortOrder: 60);

        var result = await _service.As(Caller, _actorUserId).CreateDefinitionAsync(input);

        result.Succeeded.Should().BeTrue();
        var created = await _service.GetDefinitionBySlugAsync(input.Slug);
        created.Should().NotBeNull();
        created.Name.Should().Be("Sound Lead");
        created.SlotCount.Should().Be(1);
        created.MinimumRequired.Should().Be(0);

        // Audit happens AFTER save.
        await AuditLog.Received(1).LogAsync(
            CampsAuditActions.CampRoleDefinitionCreated,
            nameof(CampRoleDefinition),
            created.Id,
            Arg.Any<string>());
    }

    [HumansFact]
    public async Task CreateDefinition_DuplicateName_IsRejected()
    {
        await SeedDefinitionAsync();

        var input = new CampRoleDefinitionInput(
            Name: "Consent Lead", Slug: "consent-lead-2", Description: null,
            SlotCount: 1, MinimumRequired: 1, SortOrder: 99);

        var result = await _service.As(Caller, _actorUserId).CreateDefinitionAsync(input);

        result.Succeeded.Should().BeFalse();
        result.ErrorMessage.Should().Contain("already exists");
        (await _service.ListDefinitionsAsync(true)).Should().ContainSingle();
        AuditLog.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task CreateDefinition_MinimumAboveSlots_IsRejected()
    {
        var input = new CampRoleDefinitionInput(
            Name: "Bad Role", Slug: "bad-role", Description: null,
            SlotCount: 1, MinimumRequired: 2, SortOrder: 99);

        var result = await _service.As(Caller, _actorUserId).CreateDefinitionAsync(input);

        result.Succeeded.Should().BeFalse();
        result.ErrorMessage.Should().StartWith("Minimum required");
        (await _service.ListDefinitionsAsync(true)).Should().BeEmpty();
    }

    [HumansTheory]
    [Xunit.InlineData("")]
    [Xunit.InlineData("bad--slug")]
    [Xunit.InlineData("create")]
    public async Task DefinitionForms_InvalidSlug_RefuseWithoutWriting(string slug)
    {
        var definition = await SeedDefinitionAsync();
        var create = await _service.As(Caller, _actorUserId).CreateDefinitionAsync(
            new CampRoleDefinitionInput("Worker", slug, null, 1, 0, 0));
        var update = await _service.As(Caller, _actorUserId).UpdateDefinitionAsync(definition.Id,
            new CampRoleDefinitionInput("Worker", slug, null, 1, 0, 0));

        create.Succeeded.Should().BeFalse();
        create.ErrorMessage.Should().NotBeNullOrEmpty();
        update.Status.Should().Be(UpdateCampRoleDefinitionStatus.Rejected);
        update.ErrorMessage.Should().Be(create.ErrorMessage);
        var stored = (await _service.ListDefinitionsAsync(true)).Should().ContainSingle().Subject;
        stored.Name.Should().Be(definition.Name);
        stored.Slug.Should().Be(definition.Slug);
        AuditLog.ReceivedCalls().Should().BeEmpty();
    }

    [HumansFact]
    public async Task SeedSystemRoles_DefinitionRefused_Throws()
    {
        await SeedDefinitionAsync();
        var act = () => ((ICampRoleSeeding)_service).CreateDefinitionForSeedAsync(
            "Consent Lead", "new-slug", null, 1, 0, 0, _actorUserId);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*already exists*");
    }

    [HumansFact]
    public async Task UpdateDefinition_Valid_SavesWithAudit()
    {
        var def = await SeedDefinitionAsync("Old Name", slotCount: 1);

        var input = new CampRoleDefinitionInput(
            Name: "New Name", Slug: "new-name", Description: "Updated description",
            SlotCount: 2, MinimumRequired: 0, SortOrder: 99);

        var result = await _service.As(Caller, _actorUserId).UpdateDefinitionAsync(def.Id, input);

        result.Status.Should().Be(UpdateCampRoleDefinitionStatus.Updated);
        result.SuccessMessage.Should().Be("Updated camp role 'New Name'.");
        var updated = await _service.GetDefinitionByIdAsync(def.Id);
        updated!.Name.Should().Be("New Name");
        updated.SlotCount.Should().Be(2);
        updated.MinimumRequired.Should().Be(0);

        await AuditLog.Received(1).LogAsync(
            CampsAuditActions.CampRoleDefinitionUpdated,
            nameof(CampRoleDefinition),
            def.Id,
            Arg.Any<string>());
    }

    [HumansFact]
    public async Task UpdateDefinition_DuplicateName_IsRejected()
    {
        await SeedDefinitionAsync();
        var def2 = await SeedDefinitionAsync("LNT");

        var input = new CampRoleDefinitionInput(
            Name: "Consent Lead", Slug: "consent-lead", Description: null,
            SlotCount: def2.SlotCount, MinimumRequired: def2.MinimumRequired,
            SortOrder: def2.SortOrder);

        var result = await _service.As(Caller, _actorUserId).UpdateDefinitionAsync(def2.Id, input);

        result.Status.Should().Be(UpdateCampRoleDefinitionStatus.Rejected);
        result.ErrorMessage.Should().Contain("already exists");
        (await _service.GetDefinitionByIdAsync(def2.Id))!.Name.Should().Be("LNT");
    }

    [HumansFact]
    public async Task UpdateDefinition_NotFound_ReturnsFalse()
    {
        var input = new CampRoleDefinitionInput(
            Name: "Anything", Slug: "anything", Description: null,
            SlotCount: 1, MinimumRequired: 0, SortOrder: 0);

        var result = await _service.As(Caller, _actorUserId).UpdateDefinitionAsync(Guid.NewGuid(), input);

        result.Status.Should().Be(UpdateCampRoleDefinitionStatus.NotFound);
    }

    [HumansFact]
    public async Task DeactivateDefinition_Found_StampsWithAudit()
    {
        var def = await SeedDefinitionAsync("Will Be Deactivated");

        var ok = await _service.As(Caller, _actorUserId).DeactivateDefinitionAsync(def.Id);

        ok.Should().BeTrue();
        var reloaded = await _service.GetDefinitionByIdAsync(def.Id);
        reloaded!.DeactivatedAt.Should().NotBeNull();

        await AuditLog.Received(1).LogAsync(
            CampsAuditActions.CampRoleDefinitionDeactivated,
            nameof(CampRoleDefinition), def.Id, Arg.Any<string>());
    }

    [HumansFact]
    public async Task DeactivateDefinition_NotFound_ReturnsFalse()
    {
        var ok = await _service.As(Caller, _actorUserId).DeactivateDefinitionAsync(Guid.NewGuid());
        ok.Should().BeFalse();
    }

    [HumansFact]
    public async Task ReactivateDefinition_Deactivated_ClearsStampWithAudit()
    {
        var def = await SeedDefinitionAsync("Was Deactivated", deactivated: true);

        var ok = await _service.As(Caller, _actorUserId).ReactivateDefinitionAsync(def.Id);

        ok.Should().BeTrue();
        var reloaded = await _service.GetDefinitionByIdAsync(def.Id);
        reloaded!.DeactivatedAt.Should().BeNull();

        await AuditLog.Received(1).LogAsync(
            CampsAuditActions.CampRoleDefinitionReactivated,
            nameof(CampRoleDefinition), def.Id, Arg.Any<string>());
    }

    [HumansFact]
    public async Task Unassign_Found_DeletesWithAudit()
    {
        var (_, season) = await SeedCampWithSeasonAsync();
        var def = await SeedDefinitionAsync();
        var member = await SeedActiveMemberAsync(season.Id);
        var assignment = new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = def.Id,
            CampMemberId = member.Id,
        };
        CampsDb.CampRoleAssignments.Add(assignment);
        await SaveAllAsync();

        var ok = await _service.As(Caller, _actorUserId).UnassignAsync(assignment.Id);

        ok.Should().BeTrue();
        (await CampsDb.CampRoleAssignments.CountAsync()).Should().Be(0);

        await AuditLog.Received(1).LogAsync(
            CampsAuditActions.CampRoleUnassigned, nameof(CampRoleAssignment),
            assignment.Id, Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string?>());
    }

    [HumansFact]
    public async Task UnassignAsync_UnmovedSeasonLead_EndsTheLead()
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        var def = await SeedLeadDefinitionAsync(slotCount: 2);
        var member = await SeedActiveMemberAsync(season.Id);
        CampsDb.CampRoleAssignments.Add(new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = def.Id,
            CampMemberId = member.Id,
        });
        await SaveAllAsync();
        var slot = (await _service.BuildPanelAsync(season.Id)).Rows.Single().Holders.Should().ContainSingle().Subject;
        (await _service.GetAssignmentByIdAsync(slot.AssignmentId))!.CampId.Should().Be(camp.Id);

        (await _service.As(Caller, _actorUserId).UnassignAsync(slot.AssignmentId)).Should().BeTrue();

        (await _service.BuildPanelAsync(season.Id)).Rows.Should().BeEmpty();
        await AuditLog.Received(1).LogAsync(CampsAuditActions.CampRoleUnassigned, nameof(Camp),
            camp.Id, Arg.Any<string>(), member.UserId, AuditSubjectTypes.User);
    }

    private async Task<CampRoleDefinition> SeedLeadDefinitionAsync(int slotCount)
    {
        var def = await SeedDefinitionAsync(slotCount: slotCount);
        def.SpecialRole = CampSpecialRole.Lead;
        await SaveAllAsync();
        return def;
    }

    [HumansFact]
    public async Task Unassign_NotFound_ReturnsFalse()
    {
        var ok = await _service.As(Caller, _actorUserId).UnassignAsync(Guid.NewGuid());
        ok.Should().BeFalse();
    }

    [HumansFact]
    public async Task BuildPanel_PeopleNotMovedYet_AreAllItLists()
    {
        var (_, season) = await SeedCampWithSeasonAsync();
        var def1 = await SeedDefinitionAsync(slotCount: 2);
        await SeedDefinitionAsync("LNT", slotCount: 1);
        var member1 = await SeedActiveMemberAsync(season.Id);

        CampsDb.CampRoleAssignments.Add(
            new CampRoleAssignment
            {
                Id = Guid.NewGuid(),
                CampSeasonId = season.Id,
                CampRoleDefinitionId = def1.Id,
                CampMemberId = member1.Id,
                AssignedAt = Clock.GetCurrentInstant(),
                AssignedByUserId = _actorUserId,
            });
        await SaveAllAsync();

        var panel = await _service.BuildPanelAsync(season.Id);

        var row = panel.Rows.Should().ContainSingle().Which;
        row.Definition.Id.Should().Be(def1.Id);
        row.Holders.Should().ContainSingle().Which.UserId.Should().Be(member1.UserId);
    }

    [HumansFact]
    public async Task DirectoryRoleSummaries_ActiveDefinitions_AllIncluded()
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        var consent = await SeedDefinitionAsync(slotCount: 2, minimumRequired: 1);
        consent.SortOrder = -1;
        // minimumRequired: 0 — excluded from the compliance report, but the directory shows ALL active roles.
        await SeedDefinitionAsync("Power", slotCount: 3, minimumRequired: 0);
        var member = await SeedActiveMemberAsync(season.Id);

        CampsDb.CampRoleAssignments.Add(
            new CampRoleAssignment { Id = Guid.NewGuid(), CampSeasonId = season.Id, CampRoleDefinitionId = consent.Id, CampMemberId = member.Id, AssignedAt = Clock.GetCurrentInstant(), AssignedByUserId = _actorUserId });
        await SaveAllAsync();

        _campAccess.GetCampSeasonsForComplianceAsync(Event2026.EventSettingsId, Arg.Any<CancellationToken>())
            .Returns([(camp.Id, season.Name, camp.Slug, season.Id, season.Status, season.MemberCount, null)]);

        var summaries = await _service.GetDirectoryRoleSummariesAsync(Event2026.EventSettingsId);

        summaries.Should().ContainKey(season.Id);
        var rows = summaries[season.Id];
        rows.Should().HaveCount(2);
        rows.Should().ContainEquivalentOf(new CampDirectoryRoleSummary("Consent Lead", 1, 2) { SortOrder = -1 });
        rows.Should().ContainEquivalentOf(new CampDirectoryRoleSummary("Power", 0, 3));
    }

    [HumansFact]
    public async Task DirectoryRoleSummaries_NoAssignments_ReportsZeroFilled()
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        await SeedDefinitionAsync("LNT", slotCount: 1, minimumRequired: 1);

        _campAccess.GetCampSeasonsForComplianceAsync(Event2026.EventSettingsId, Arg.Any<CancellationToken>())
            .Returns([(camp.Id, season.Name, camp.Slug, season.Id, season.Status, season.MemberCount, null)]);

        var summaries = await _service.GetDirectoryRoleSummariesAsync(Event2026.EventSettingsId);

        summaries[season.Id].Single().Should().BeEquivalentTo(new CampDirectoryRoleSummary("LNT", 0, 1));
    }

    [HumansFact]
    public async Task DirectoryRoleSummaries_CampChangedLeadPlaces_ShowsCampsNumber()
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        var lead = await SeedDefinitionAsync("Camp Lead", slotCount: 2, minimumRequired: 1);
        lead.SpecialRole = CampSpecialRole.Lead;
        await SaveAllAsync();
        var role = await Roles.CreateAsync(CampOwner.Of(camp.Id), new RoleInput(
            "Camp Lead", null, null, 5, [], 0, RolePeriod.YearRound, null, IsPublic: true, IsCoordinator: true, []));
        await Roles.AssignAsync(role.Role!.Id, Guid.NewGuid());

        _campAccess.GetCampSeasonsForComplianceAsync(Event2026.EventSettingsId, Arg.Any<CancellationToken>())
            .Returns([(camp.Id, season.Name, camp.Slug, season.Id, season.Status, season.MemberCount, null)]);

        var summaries = await _service.GetDirectoryRoleSummariesAsync(Event2026.EventSettingsId);

        summaries[season.Id].Single().Should().BeEquivalentTo(new CampDirectoryRoleSummary("Camp Lead", 1, 5));
    }

    [HumansFact]
    public async Task Compliance_Assignees_JoinByDefinitionId()
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        // Sort order puts "LNT" before "Consent Lead" regardless of name.
        var consent = await SeedDefinitionAsync(slotCount: 2, minimumRequired: 2);
        var lnt = await SeedDefinitionAsync("LNT", slotCount: 1, minimumRequired: 1);
        lnt.SortOrder = -5;
        await SaveAllAsync();
        var member = await SeedActiveMemberAsync(season.Id);

        CampsDb.CampRoleAssignments.Add(new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = consent.Id,
            CampMemberId = member.Id,
            AssignedAt = Clock.GetCurrentInstant(),
            AssignedByUserId = _actorUserId,
        });
        await SaveAllAsync();

        _campAccess.GetCampSeasonsForComplianceAsync(Event2026.EventSettingsId, Arg.Any<CancellationToken>())
            .Returns([(camp.Id, season.Name, camp.Slug, season.Id, season.Status, 25, 7)]);

        var matrix = await _service.BuildComplianceMatrixAsync(Event2026.EventSettingsId);

        matrix!.Event.Should().Be(Event2026);
        matrix.Roles.Select(r => (r.Name, r.SortOrder)).Should().BeEquivalentTo([("LNT", -5), ("Consent Lead", 0)]);

        var row = matrix.Rows.Single();
        row.CampName.Should().Be(season.Name);
        row.CampSlug.Should().Be(camp.Slug);
        row.JoinedMemberCount.Should().Be(7);
        row.TargetMemberCount.Should().Be(25);
        row.Cells.Should().HaveCount(2);
        row.Cells[matrix.Roles.ToList().FindIndex(role => role.Id == lnt.Id)].AssigneeUserIds.Should().BeEmpty();
        row.Cells[matrix.Roles.ToList().FindIndex(role => role.Id == consent.Id)].AssigneeUserIds.Should().Equal(member.UserId);

        var camps = Substitute.For<ICampService>();
        camps.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { Events = [Event2026] });
        var controller = new CampComplianceController(camps, _service, _userService);
        var result = await controller.Compliance(Event2026.EventSettingsId);
        var model = result.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<CampComplianceViewModel>().Which;
        model.Roles.Select(role => role.Name).Should().Equal("LNT", "Consent Lead");
        model.Rows.Single().Cells[0].AssigneeUserIds.Should().BeEmpty();
        model.Rows.Single().Cells[0].Shortfall.Should().Be(1);
        model.Rows.Single().Cells[1].AssigneeUserIds.Should().Equal(member.UserId);
        model.Rows.Single().Cells[1].Shortfall.Should().Be(1);
        model.Roles.Select(role => role.MinimumRequired).Should().Equal(1, 2);
    }

    [HumansTheory]
    [Xunit.InlineData(20, 0)]
    [Xunit.InlineData(30, 1)]
    [Xunit.InlineData(120, 2)]
    public async Task SizeSteps_CampSize_SetsThePlaces(int people, int expected)
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        await _service.As(Caller, _actorUserId).CreateDefinitionAsync(new CampRoleDefinitionInput("LNT", "lnt", null, 0, 2, 0)
        {
            SizeSteps = [new(100, 2), new(30, 1)],
        });
        await SeasonRolesOver(new CampRepository(CampsDbFactory)).SyncAsync(new Dictionary<Guid, int> { [season.Id] = people });
        _campAccess.GetCampSeasonsForComplianceAsync(Event2026.EventSettingsId, Arg.Any<CancellationToken>())
            .Returns([(camp.Id, season.Name, camp.Slug, season.Id, season.Status, people, null)]);

        var roles = (await Roles.GetRolesAsync()).Where(r => r.Owner == CampSeasonOwner.Of(season.Id));
        var matrix = await _service.BuildComplianceMatrixAsync(Event2026.EventSettingsId);
        var directory = await _service.GetDirectoryRoleSummariesAsync(Event2026.EventSettingsId);

        roles.Sum(r => r.SlotCount).Should().Be(expected);
        matrix!.Rows.Single().Cells.Single().MinimumRequired.Should().Be(expected);
        directory[season.Id].Sum(r => r.SlotCount).Should().Be(expected);
    }

    [HumansFact]
    public async Task SyncAsync_CampShrinks_HeldPlacesStay()
    {
        var (_, season) = await SeedCampWithSeasonAsync();
        await _service.As(Caller, _actorUserId).CreateDefinitionAsync(
            new CampRoleDefinitionInput("LNT", "lnt", null, 0, 0, 0) { SizeSteps = [new(30, 3)] });
        var seasonRoles = SeasonRolesOver(new CampRepository(CampsDbFactory));
        await seasonRoles.SyncAsync(new Dictionary<Guid, int> { [season.Id] = 40 });
        var holder = Guid.NewGuid();
        await Roles.AssignAsync((await Roles.GetRolesAsync()).Single().Id, holder);

        await seasonRoles.SyncAsync(new Dictionary<Guid, int> { [season.Id] = 10 });

        var role = (await Roles.GetRolesAsync()).Single();
        role.SlotCount.Should().Be(1);
        role.Holders.Should().ContainSingle().Which.UserId.Should().Be(holder);
        (await _service.GetExpectedAsync())["barrios-2026-lnt@nobodies.team"].Should().Equal(holder);
    }

    [HumansFact]
    public async Task BuildComplianceMatrix_NotActiveOrFull_IsExcluded()
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        await SeedDefinitionAsync();

        _campAccess.GetCampSeasonsForComplianceAsync(Event2026.EventSettingsId, Arg.Any<CancellationToken>())
            .Returns([
                (camp.Id, "Active Camp", camp.Slug, season.Id, CampSeasonStatus.Active, 10, null),
                (camp.Id, "Full Camp", camp.Slug, Guid.NewGuid(), CampSeasonStatus.Full, 10, null),
                (camp.Id, "Pending Camp", camp.Slug, Guid.NewGuid(), CampSeasonStatus.Pending, 10, null),
            ]);

        var matrix = await _service.BuildComplianceMatrixAsync(Event2026.EventSettingsId);

        matrix!.Rows.Select(r => r.CampName).Should().BeEquivalentTo(["Active Camp", "Full Camp"]);
    }

    [HumansFact]
    public async Task BuildComplianceMatrix_InactiveMembers_AreExcluded()
    {
        var (camp, season) = await SeedCampWithSeasonAsync();
        var def = await SeedDefinitionAsync();

        var removedMember = new CampMember
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            UserId = Guid.NewGuid(),
            Status = CampMemberStatus.Removed,
            RequestedAt = Clock.GetCurrentInstant(),
            RemovedAt = Clock.GetCurrentInstant(),
        };
        CampsDb.CampMembers.Add(removedMember);
        CampsDb.CampRoleAssignments.Add(new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = def.Id,
            CampMemberId = removedMember.Id,
            AssignedAt = Clock.GetCurrentInstant(),
            AssignedByUserId = _actorUserId,
        });
        await SaveAllAsync();

        _campAccess.GetCampSeasonsForComplianceAsync(Event2026.EventSettingsId, Arg.Any<CancellationToken>())
            .Returns([(camp.Id, season.Name, camp.Slug, season.Id, season.Status, 10, null)]);

        var matrix = await _service.BuildComplianceMatrixAsync(Event2026.EventSettingsId);

        matrix!.Rows.Single().Cells.Single().AssigneeUserIds.Should().BeEmpty();
    }

    [HumansFact]
    public async Task GetExpected_ActiveRoles_GetOneKeyPerYear()
    {
        var (_, season) = await SeedCampWithSeasonAsync();
        var def = await SeedDefinitionAsync(slug: "consent-lead");
        var member = await SeedActiveMemberAsync(season.Id);

        CampsDb.CampRoleAssignments.Add(new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = def.Id,
            CampMemberId = member.Id,
            AssignedAt = Clock.GetCurrentInstant(),
            AssignedByUserId = _actorUserId,
        });
        await SaveAllAsync();

        _campAccess.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { Events = [Event2026] });

        var result = await _service.GetExpectedAsync();

        result.Should().ContainKey("barrios-2026-consent-lead@nobodies.team");
        result["barrios-2026-consent-lead@nobodies.team"]
            .Should().Equal(member.UserId);
    }

    [HumansFact]
    public async Task GetExpected_TwoEventsInYear_ShareTheGroup()
    {
        var autumn = Event2026 with { EventSettingsId = Guid.NewGuid(), EventName = "Autumn 2026" };
        var closed = Event2026 with { EventSettingsId = Guid.NewGuid(), EventName = "Closed 2026", RegistrationOpen = false };
        var def = await SeedDefinitionAsync(slug: "consent-lead");
        var holders = new List<Guid>();
        foreach (var campEvent in new[] { Event2026, autumn, closed })
        {
            var (_, season) = await SeedCampWithSeasonAsync(campEvent.EventSettingsId);
            var member = await SeedActiveMemberAsync(season.Id);
            holders.Add(member.UserId);
            CampsDb.CampRoleAssignments.Add(new CampRoleAssignment
            {
                Id = Guid.NewGuid(),
                CampSeasonId = season.Id,
                CampRoleDefinitionId = def.Id,
                CampMemberId = member.Id,
                AssignedAt = Clock.GetCurrentInstant(),
                AssignedByUserId = _actorUserId,
            });
        }
        await SaveAllAsync();
        _campAccess.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { Events = [Event2026, autumn, closed] });

        var result = await _service.GetExpectedAsync();

        result["barrios-2026-consent-lead@nobodies.team"].Should().BeEquivalentTo(holders.Take(2));
    }

    [HumansFact]
    public async Task GetExpected_DeactivatedDefinition_IsExcluded()
    {
        var (_, season) = await SeedCampWithSeasonAsync();
        var def = await SeedDefinitionAsync("Old", slug: "old", deactivated: true);
        var member = await SeedActiveMemberAsync(season.Id);

        CampsDb.CampRoleAssignments.Add(new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = def.Id,
            CampMemberId = member.Id,
            AssignedAt = Clock.GetCurrentInstant(),
            AssignedByUserId = _actorUserId,
        });
        await SaveAllAsync();

        _campAccess.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { Events = [Event2026] });

        var result = await _service.GetExpectedAsync();

        // No key should claim the deactivated role's slug.
        result.Keys.Should().NotContain(k => k.Contains("-old@", StringComparison.OrdinalIgnoreCase));
    }

    [HumansFact]
    public async Task GetExpected_EmptySlug_IsExcluded()
    {
        // Empty Slug = admin hasn't assigned a slug to this role yet → no
        // Google Group is provisioned and the role does not appear in the
        // membership-source's claim list.
        var (_, season) = await SeedCampWithSeasonAsync();
        var def = await SeedDefinitionAsync("No Slug Yet", slug: "");
        var member = await SeedActiveMemberAsync(season.Id);

        CampsDb.CampRoleAssignments.Add(new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = def.Id,
            CampMemberId = member.Id,
            AssignedAt = Clock.GetCurrentInstant(),
            AssignedByUserId = _actorUserId,
        });
        await SaveAllAsync();

        _campAccess.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { Events = [Event2026] });

        var result = await _service.GetExpectedAsync();

        // No key for the slug-less role.
        result.Should().BeEmpty(
            because: "definitions with an empty Slug do not get a Google Group and must not appear in expected claims");
    }

    [HumansFact]
    public async Task GetExpected_InactiveMember_IsExcluded()
    {
        var (_, season) = await SeedCampWithSeasonAsync();
        var def = await SeedDefinitionAsync(slug: "consent-lead");

        // Seed a member that is NOT Active (Removed).
        var inactiveMember = new CampMember
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            UserId = Guid.NewGuid(),
            Status = CampMemberStatus.Removed,
            RequestedAt = Clock.GetCurrentInstant(),
            RemovedAt = Clock.GetCurrentInstant(),
        };
        CampsDb.CampMembers.Add(inactiveMember);

        var activeMember = await SeedActiveMemberAsync(season.Id);

        await CampsDb.CampRoleAssignments.AddRangeAsync(
            new CampRoleAssignment
            {
                Id = Guid.NewGuid(),
                CampSeasonId = season.Id,
                CampRoleDefinitionId = def.Id,
                CampMemberId = inactiveMember.Id,
                AssignedAt = Clock.GetCurrentInstant(),
                AssignedByUserId = _actorUserId,
            },
            new CampRoleAssignment
            {
                Id = Guid.NewGuid(),
                CampSeasonId = season.Id,
                CampRoleDefinitionId = def.Id,
                CampMemberId = activeMember.Id,
                AssignedAt = Clock.GetCurrentInstant(),
                AssignedByUserId = _actorUserId,
            });
        await SaveAllAsync();

        _campAccess.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new CampSettingsInfo { Events = [Event2026] });

        var result = await _service.GetExpectedAsync();

        // Service-layer filtering: stale assignments whose CampMember is no longer Active
        // must not appear as expected group members. The orchestrator's user-state filter
        // catches suspended/rejected users; per-section sources are responsible for keeping
        // their own data clean of dangling member references.
        var key = "barrios-2026-consent-lead@nobodies.team";
        result.Should().ContainKey(key);
        result[key].Should().NotContain(inactiveMember.UserId);
        result[key].Should().Contain(activeMember.UserId);
    }

    private async Task<CampRoleDefinition> SeedDefinitionAsync(
        string name = "Consent Lead", int slotCount = 2, int minimumRequired = 1,
        bool deactivated = false, string? slug = null)
    {
        var def = new CampRoleDefinition
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug ?? Base.Helpers.SlugHelper.GenerateSlug(name) + "-" + Guid.NewGuid().ToString("N")[..6],
            SlotCount = slotCount,
            MinimumRequired = minimumRequired,
            CreatedAt = Clock.GetCurrentInstant(),
            UpdatedAt = Clock.GetCurrentInstant(),
            DeactivatedAt = deactivated ? Clock.GetCurrentInstant() : null,
        };
        CampsDb.CampRoleDefinitions.Add(def);
        await SaveAllAsync();
        return def;
    }

    private async Task<(Camp camp, CampSeason season)> SeedCampWithSeasonAsync(Guid? eventSettingsId = null)
    {
        var camp = new Camp
        {
            Id = Guid.NewGuid(),
            Slug = $"camp-{Guid.NewGuid():N}"[..12],
        };
        var season = new CampSeason
        {
            Id = Guid.NewGuid(),
            CampId = camp.Id,
            EventSettingsId = eventSettingsId ?? Event2026.EventSettingsId,
            Name = "Test Camp",
            Status = CampSeasonStatus.Active,
        };
        CampsDb.Camps.Add(camp);
        CampsDb.CampSeasons.Add(season);
        await SaveAllAsync();
        return (camp, season);
    }

    private async Task<CampMember> SeedActiveMemberAsync(Guid seasonId)
    {
        var member = new CampMember
        {
            Id = Guid.NewGuid(),
            CampSeasonId = seasonId,
            UserId = Guid.NewGuid(),
            Status = CampMemberStatus.Active,
            RequestedAt = Clock.GetCurrentInstant(),
            ConfirmedAt = Clock.GetCurrentInstant(),
            ConfirmedByUserId = _actorUserId,
        };
        CampsDb.CampMembers.Add(member);
        await SaveAllAsync();
        return member;
    }

    [HumansFact]
    public async Task UpdateDefinition_SystemRoleRename_IsRejected()
    {
        var def = new CampRoleDefinition
        {
            Id = Guid.NewGuid(),
            Name = CampSystemRoles.CampLeadName,
            Slug = CampSystemRoles.CampLeadSlug,
            SlotCount = CampSystemRoles.CampLeadSlotCount,
            MinimumRequired = CampSystemRoles.CampLeadMinimumRequired,
            SortOrder = CampSystemRoles.CampLeadSortOrder,
            SpecialRole = CampSpecialRole.Lead,
            CreatedAt = Clock.GetCurrentInstant(),
            UpdatedAt = Clock.GetCurrentInstant(),
        };
        CampsDb.CampRoleDefinitions.Add(def);
        await SaveAllAsync();

        var input = new CampRoleDefinitionInput(
            Name: "Renamed", Slug: CampSystemRoles.CampLeadSlug, Description: null,
            SlotCount: def.SlotCount, MinimumRequired: def.MinimumRequired,
            SortOrder: def.SortOrder);

        var result = await _service.As(Caller, _actorUserId).UpdateDefinitionAsync(def.Id, input);

        result.Status.Should().Be(UpdateCampRoleDefinitionStatus.Rejected);
        result.ErrorMessage.Should().Contain("system role");
        (await _service.GetDefinitionByIdAsync(def.Id))!.Name.Should().Be(CampSystemRoles.CampLeadName);
    }

    [HumansFact]
    public async Task UpdateDefinition_SystemRoleSlotCount_IsAllowed()
    {
        var def = new CampRoleDefinition
        {
            Id = Guid.NewGuid(),
            Name = CampSystemRoles.CampLeadName,
            Slug = CampSystemRoles.CampLeadSlug,
            SlotCount = 2,
            MinimumRequired = CampSystemRoles.CampLeadMinimumRequired,
            SortOrder = CampSystemRoles.CampLeadSortOrder,
            SpecialRole = CampSpecialRole.Lead,
            CreatedAt = Clock.GetCurrentInstant(),
            UpdatedAt = Clock.GetCurrentInstant(),
        };
        CampsDb.CampRoleDefinitions.Add(def);
        await SaveAllAsync();

        var input = new CampRoleDefinitionInput(
            Name: def.Name, Slug: def.Slug, Description: "new description",
            SlotCount: 5, MinimumRequired: def.MinimumRequired,
            SortOrder: def.SortOrder);

        var result = await _service.As(Caller, _actorUserId).UpdateDefinitionAsync(def.Id, input);

        result.Status.Should().Be(UpdateCampRoleDefinitionStatus.Updated);
        var reloaded = await _service.GetDefinitionByIdAsync(def.Id);
        reloaded!.SlotCount.Should().Be(5);
    }

    [HumansFact]
    public async Task DeactivateDefinition_SystemRole_IsRejected()
    {
        var def = new CampRoleDefinition
        {
            Id = Guid.NewGuid(),
            Name = CampSystemRoles.CampLeadName,
            Slug = CampSystemRoles.CampLeadSlug,
            SlotCount = CampSystemRoles.CampLeadSlotCount,
            MinimumRequired = CampSystemRoles.CampLeadMinimumRequired,
            SortOrder = CampSystemRoles.CampLeadSortOrder,
            SpecialRole = CampSpecialRole.Lead,
            CreatedAt = Clock.GetCurrentInstant(),
            UpdatedAt = Clock.GetCurrentInstant(),
        };
        CampsDb.CampRoleDefinitions.Add(def);
        await SaveAllAsync();

        var act = async () => await _service.As(Caller, _actorUserId).DeactivateDefinitionAsync(def.Id);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*system role*");
    }

    [HumansFact]
    public async Task SeedSystemRoles_Empty_CreatesBothDefinitions()
    {
        var definitionsCreated = await _service.As(Caller, _actorUserId).SeedSystemRolesAsync();

        definitionsCreated.Should().Be(2);

        var defs = await CampsDb.CampRoleDefinitions
            .Where(d => d.SpecialRole != CampSpecialRole.None)
            .ToListAsync();
        defs.Should().HaveCount(2);
        defs.Should().Contain(d => d.SpecialRole == CampSpecialRole.Lead && d.Name == CampSystemRoles.CampLeadName);
        defs.Should().Contain(d => d.SpecialRole == CampSpecialRole.Workshop && d.Name == CampSystemRoles.WorkshopLeadName);
    }

    [HumansFact]
    public async Task SeedSystemRoles_SecondRun_ChangesNothing()
    {
        var first = await _service.As(Caller, _actorUserId).SeedSystemRolesAsync();
        first.Should().Be(2);

        var second = await _service.As(Caller, _actorUserId).SeedSystemRolesAsync();
        second.Should().Be(0);

        (await CampsDb.CampRoleDefinitions.CountAsync(d => d.SpecialRole != CampSpecialRole.None))
            .Should().Be(2);
    }
}
