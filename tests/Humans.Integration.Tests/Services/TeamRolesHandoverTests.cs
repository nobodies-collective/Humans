using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;
using Humans.Teams.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Humans.Integration.Tests.Services;

/// <summary>
/// Old team roles that meet roles already made in Roles, or teams that own none there. The old tables are gone at
/// head, so each test first takes Teams back to before their drop.
/// </summary>
public class TeamRolesHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    private const string TeamsMigrationBeforeTheDrop = "20261110062805_ScopeTeamEarlyEntryToEvent";

    private static readonly Guid Team = Guid.NewGuid();
    private static readonly Guid Coordinator = Guid.NewGuid();
    private static readonly Guid Cook = Guid.NewGuid();
    private static readonly Guid Driver = Guid.NewGuid();
    private static readonly Guid OldDriver = Guid.NewGuid();
    private static readonly Guid Landed = Guid.NewGuid();
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Bo = Guid.NewGuid();

    [HumansFact(Timeout = 180000)]
    public async Task MoveRoles_RolesAlreadyMade_JoinsMatchingOnes()
    {
        TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
        await SeedTeamAsync(isActive: true);
        await ExecuteAsync($"""
            INSERT INTO role_definitions ("Id", "OwnerKind", "OwnerId", "Name", "Slug", "SlotCount", "Priorities",
                "SortOrder", "Period", "IsPublic", "IsCoordinator", "PermissionKeys", "CreatedAt", "UpdatedAt") VALUES
                ('{Coordinator}', 'Team', '{Team}', 'Coordinator', 'coordinator', 1, 'Critical', 0, 'YearRound', true, true, '', now(), now()),
                ('{Cook}', 'Team', '{Team}', 'Cook', 'cook', 1, 'Important', 1, 'YearRound', true, false, '', now(), now()),
                ('{Driver}', 'Team', '{Team}', 'Driver', 'driver', 1, 'None', 2, 'YearRound', true, false, '', now(), now()),
                ('{Landed}', 'Team', '{Team}', 'Landed', 'landed', 1, 'None', 3, 'YearRound', true, false, '', now(), now());
            INSERT INTO role_assignments ("Id", "RoleId", "UserId", "Slot", "AssignedAt")
            VALUES (gen_random_uuid(), '{Cook}', '{Ana}', 0, now());
            """);
        await InsertOldRoleAsync(Guid.NewGuid(), "Lead", isManagement: true, isPublic: true, Ana);
        await InsertOldRoleAsync(Guid.NewGuid(), "cook", isManagement: false, isPublic: true, Bo);
        await InsertOldRoleAsync(OldDriver, "Driver", isManagement: false, isPublic: false, Bo);
        await InsertOldRoleAsync(Landed, "Landed", isManagement: false, isPublic: true, Bo);

        await ApplyAsync("teams.move-roles");

        (await HoldersAsync(Coordinator)).Should().Be($"{Ana}|0", "a team has one coordinator role");
        (await HoldersAsync(Cook)).Should().Be($"{Ana}|0,{Bo}|1");
        (await ScalarAsync($"""SELECT "SlotCount" || '|' || "Priorities" FROM role_definitions WHERE "Id" = '{Cook}'"""))
            .Should().Be("2|Important,None");
        (await HoldersAsync(Driver)).Should().BeNull("a hidden role's holder never joins a public one");
        (await HoldersAsync(OldDriver)).Should().Be($"{Bo}|0");
        var suffix = OldDriver.ToString()[..8];
        (await ScalarAsync($"""SELECT "Name" || '|' || "Slug" || '|' || "IsPublic" FROM role_definitions WHERE "Id" = '{OldDriver}'"""))
            .Should().Be($"Driver ({suffix})|driver-{suffix}|false");
        (await HoldersAsync(Landed)).Should().BeNull("it moved before, and its holder may have been removed since");
        (await PendingFirstColumnAsync("teams.move-roles")).Should().BeEmpty();
        (await ApplyAsync("teams.move-roles")).Should().Be(0);
    }

    [HumansFact(Timeout = 180000)]
    public async Task RemoveLeftoverRoles_ClosedTeam_DeletesThem()
    {
        TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
        await SeedTeamAsync(isActive: false);
        await InsertOldRoleAsync(Landed, "Lead", isManagement: true, isPublic: true, Ana);

        (await PendingFirstColumnAsync("teams.move-roles")).Should().BeEmpty();
        (await PendingFirstColumnAsync("teams.remove-leftover-roles")).Should().Contain("Handover crew");
        await ApplyAsync("teams.remove-leftover-roles");

        (await PendingFirstColumnAsync("teams.remove-leftover-roles")).Should().BeEmpty();
        (await AuditAsync("TeamRoleUnassigned", Landed))
            .Should().Be("Unassigned from role 'Lead' in Handover crew, which owns no roles");
        (await AuditAsync("TeamRoleDefinitionDeleted", Landed))
            .Should().Be("Role definition 'Lead' deleted from team Handover crew, which owns no roles");
    }

    private Task<string?> HoldersAsync(Guid role) => ScalarAsync($"""
        SELECT string_agg("UserId" || '|' || "Slot", ',' ORDER BY "Slot") FROM role_assignments WHERE "RoleId" = '{role}'
        """);

    private async Task SeedTeamAsync(bool isActive)
    {
        using (var scope = Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<TeamsDbContext>().GetService<IMigrator>()
                .MigrateAsync(TeamsMigrationBeforeTheDrop, TestContext.Current.CancellationToken);
        }

        await ExecuteAsync($"""
            INSERT INTO users ("Id", "DisplayName", "State", "UserName", "CreatedAt", "PreferredLanguage", "EmailConfirmed", "PhoneNumberConfirmed",
                "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
            SELECT id, '', 'Active', id::text, now(), 'en', false, false, false, false, 0
            FROM (VALUES ('{Ana}'::uuid), ('{Bo}'::uuid)) AS people(id);
            INSERT INTO teams ("Id", "Name", "Slug", "IsActive", "SystemTeamType", "CreatedAt", "UpdatedAt", "IsPublicPage",
                "HasBudget", "IsHidden", "IsSensitive", "EarlyEntryEnabled", "IsPromotedToDirectory")
            VALUES ('{Team}', 'Handover crew', 'handover-crew', {isActive}, 'None', now(), now(), false, false, false, false, false, false);
            INSERT INTO team_members ("Id", "TeamId", "UserId", "Role", "JoinedAt")
            VALUES ('{Ana}', '{Team}', '{Ana}', 'Member', now()), ('{Bo}', '{Team}', '{Bo}', 'Member', now());
            """);
    }

    /// <summary>One slot, held by <paramref name="holder"/>, whose membership has their own id.</summary>
    private Task InsertOldRoleAsync(Guid id, string name, bool isManagement, bool isPublic, Guid holder) => ExecuteAsync($"""
        INSERT INTO team_role_definitions ("Id", "TeamId", "Name", "Period", "Priorities", "SlotCount", "SortOrder",
            "IsManagement", "IsPublic", "CreatedAt", "UpdatedAt")
        VALUES ('{id}', '{Team}', '{name}', 'YearRound', 'None', 1, 0, {isManagement}, {isPublic}, now(), now());
        INSERT INTO team_role_assignments ("Id", "TeamRoleDefinitionId", "TeamMemberId", "SlotIndex", "AssignedAt", "AssignedByUserId")
        VALUES (gen_random_uuid(), '{id}', '{holder}', 0, now(), '{holder}');
        """);
}
