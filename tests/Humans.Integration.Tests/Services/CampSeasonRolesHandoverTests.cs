using AwesomeAssertions;
using Humans.Camps.Authorization;
using Humans.Camps.Contracts;
using Humans.Camps.Data;
using Humans.Camps.Domain;
using Humans.Camps.Services;
using Humans.Integration.Tests.Infrastructure;
using Humans.Roles.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Xunit;

namespace Humans.Integration.Tests.Services;

/// <summary>The people Camps holds in a season's roles move to roles of that season, against the real tables.</summary>
public class CampSeasonRolesHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    private static readonly Instant First = Instant.FromUtc(2025, 1, 1, 0, 0);
    private static readonly Instant Second = Instant.FromUtc(2026, 1, 1, 0, 0);
    private static readonly Guid Early = Guid.NewGuid();
    private static readonly Guid Late = Guid.NewGuid();
    private static readonly Guid Erased = Guid.NewGuid();
    private static readonly Guid Joined = Guid.NewGuid();

    [HumansFact(Timeout = 180000)]
    public async Task MoveSeasonRoles_Holders_HoldTheSeasonsRoles()
    {
        var ct = TestContext.Current.CancellationToken;
        await SeedPeopleAsync();
        var camp = new Camp { Id = Guid.NewGuid(), Slug = "moving-camp", ContactEmail = "camp@localhost", ContactPhone = "", CreatedByUserId = Early };
        var (moving, started, past) = (Season(camp.Id), Season(camp.Id), Season(camp.Id, CampSeasonStatus.Withdrawn));
        var lnt = Definition("LNT lead", slots: 1, minimum: 1);
        var sound = Definition("Sound", slots: 0, minimum: 0);
        sound.SizeSteps = [new(30, 1), new(100, 2)];
        var former = Definition("Flag bearer", slots: 1, minimum: 0);
        former.DeactivatedAt = Second;
        await using (var ctx = await ContextAsync(ct))
        {
            ctx.Camps.Add(camp);
            ctx.CampSeasons.AddRange(moving, started, past);
            ctx.CampRoleDefinitions.AddRange(lnt, sound, former);
            Hold(ctx, moving, lnt, Late, Second);
            Hold(ctx, moving, lnt, Early, First);
            Hold(ctx, moving, lnt, Erased, First);
            Hold(ctx, past, former, Early, First);
            Hold(ctx, started, lnt, Late, Second);
            await ctx.SaveChangesAsync(ct);
        }
        // This season got its role and a holder on the new version before the move ran.
        await ExecuteAsync($"""
            WITH role AS (
                INSERT INTO role_definitions ("Id", "OwnerKind", "OwnerId", "Name", "Slug", "SlotCount", "Priorities", "SortOrder", "Period",
                    "IsPublic", "IsCoordinator", "PermissionKeys", "CreatedAt", "UpdatedAt")
                VALUES (gen_random_uuid(), 'CampSeason', '{started.Id}', 'LNT lead', 'lnt-lead', 1, 'Critical', 0, 'YearRound', true, false, '', now(), now())
                RETURNING "Id")
            INSERT INTO role_assignments ("Id", "RoleId", "UserId", "Slot", "AssignedAt") SELECT gen_random_uuid(), "Id", '{Joined}', 0, now() FROM role;
            """);
        Factory.Services.GetRequiredService<Humans.Roles.Services.CachingRoleService>().Clear();
        (await HoldersAsync(moving, ct)).Should().BeEquivalentTo([Early, Late, Erased]);
        (await HoldersAsync(started, ct)).Should().BeEquivalentTo([Joined, Late]);

        await ApplyAsync(CampSeasonRolesHandover.Key);

        (await HoldersAsync(moving, ct)).Should().BeEquivalentTo([Early, Late]);
        (await HoldersAsync(started, ct)).Should().BeEquivalentTo([Joined, Late]);
        (await RolesAsync(moving)).Should().Be($"LNT lead|lnt-lead|2|Critical,None|true|false|{Early}|0,{Late}|1");
        (await RolesAsync(started)).Should().Be($"LNT lead|lnt-lead|2|Critical,None|true|false|{Joined}|0,{Late}|1");
        (await RolesAsync(past)).Should().Be($"Flag bearer|flag-bearer|1|None|true|false|{Early}|0");
        (await ScalarAsync("""SELECT count(*)::text FROM camp_role_assignments""")).Should().Be("0");
        (await ScalarAsync("""
            SELECT count(*)::text FROM audit_log_entries WHERE "Description" LIKE 'Moved into role ''%'' on moving-camp, Moving camp'
            """)).Should().Be("4");
        (await PendingFirstColumnAsync(CampSeasonRolesHandover.Key)).Should().BeEmpty();
        (await ApplyAsync(CampSeasonRolesHandover.Key)).Should().Be(0);

        await using var saved = await ContextAsync(ct);
        (await saved.CampRoleDefinitions.SingleAsync(d => d.Id == sound.Id, ct)).SizeSteps
            .Should().Equal(new CampRoleSizeStep(30, 1), new CampRoleSizeStep(100, 2));
    }

    private Task SeedPeopleAsync() => ExecuteAsync($"""
        INSERT INTO users ("Id", "DisplayName", "State", "UserName", "CreatedAt", "PreferredLanguage", "EmailConfirmed", "PhoneNumberConfirmed",
            "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
        SELECT id, '', state, id::text, now(), 'en', false, false, false, false, 0
        FROM (VALUES ('{Early}'::uuid, 'Active'), ('{Late}', 'Active'), ('{Erased}', 'Deleted'), ('{Joined}', 'Active')) AS people(id, state);
        """);

    private static CampRoleDefinition Definition(string name, int slots, int minimum) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Slug = name.ToLowerInvariant().Replace(' ', '-'),
        SlotCount = slots,
        MinimumRequired = minimum,
        CreatedAt = First,
        UpdatedAt = First,
    };

    private static CampSeason Season(Guid campId, CampSeasonStatus status = CampSeasonStatus.Active) => new()
    {
        Id = Guid.NewGuid(),
        CampId = campId,
        EventSettingsId = Guid.NewGuid(),
        Name = "Moving camp",
        BlurbLong = "",
        BlurbShort = "",
        Languages = "",
        Vibes = [],
        Status = status,
        CreatedAt = First,
        UpdatedAt = First,
    };

    private static void Hold(CampsDbContext ctx, CampSeason season, CampRoleDefinition role, Guid userId, Instant at)
    {
        var member = new CampMember { Id = Guid.NewGuid(), CampSeasonId = season.Id, UserId = userId, Status = CampMemberStatus.Active, RequestedAt = at };
        ctx.CampMembers.Add(member);
        ctx.CampRoleAssignments.Add(new CampRoleAssignment
        {
            Id = Guid.NewGuid(),
            CampSeasonId = season.Id,
            CampRoleDefinitionId = role.Id,
            CampMemberId = member.Id,
            AssignedAt = at,
            AssignedByUserId = userId,
        });
    }

    private Task<CampsDbContext> ContextAsync(CancellationToken ct) =>
        Factory.Services.GetRequiredService<IDbContextFactory<CampsDbContext>>().CreateDbContextAsync(ct);

    /// <summary>As Camps reads them, through the roles cache.</summary>
    private async Task<IReadOnlyList<Guid>> HoldersAsync(CampSeason season, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateScope();
        return [.. (await scope.ServiceProvider.GetRequiredService<CampSeasonRoles>().GetHoldersAsync([season.EventSettingsId], ct)).Select(h => h.UserId)];
    }

    private Task<string?> RolesAsync(CampSeason season) => ScalarAsync($"""
        SELECT string_agg(concat_ws('|', r."Name", r."Slug", r."SlotCount", r."Priorities", r."IsPublic"::text, r."IsCoordinator"::text,
            (SELECT string_agg(a."UserId" || '|' || a."Slot", ',' ORDER BY a."Slot") FROM role_assignments a WHERE a."RoleId" = r."Id")), ';' ORDER BY r."Name")
        FROM role_definitions r WHERE r."OwnerKind" = '{CampSeasonOwner.Kind}' AND r."OwnerId" = '{season.Id}'
        """);
}
