using AwesomeAssertions;
using Humans.Base.Authorization;
using Humans.Camps.Contracts;
using Humans.Camps.Data;
using Humans.Camps.Domain;
using Humans.Camps.Services;
using Humans.Integration.Tests.Infrastructure;
using Humans.Roles.Contracts;
using Humans.Roles.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Xunit;

namespace Humans.Integration.Tests.Services;

/// <summary>Leads held on a camp's seasons move to the camp's role in Roles, against the real tables.</summary>
public class CampLeadsHandoverTests(HumansTestDatabase database) : EventIdsHandoverTestBase(database)
{
    private static readonly Instant First = Instant.FromUtc(2025, 1, 1, 0, 0);
    private static readonly Instant Second = Instant.FromUtc(2026, 1, 1, 0, 0);
    private static readonly Guid Returning = Guid.NewGuid();
    private static readonly Guid Newer = Guid.NewGuid();
    private static readonly Guid Former = Guid.NewGuid();
    private static readonly Guid Erased = Guid.NewGuid();
    private static readonly Guid Workshop = Guid.NewGuid();
    private static readonly Guid Joined = Guid.NewGuid();

    [HumansFact(Timeout = 180000)]
    public async Task MoveLeads_SeasonLeads_HoldTheCampsRoleOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        await SeedPeopleAsync();
        var (camp, started) = (Guid.NewGuid(), Guid.NewGuid());
        await using (var ctx = await ContextAsync(ct))
        {
            var lead = Definition(CampSpecialRole.Lead);
            var other = Definition(CampSpecialRole.Workshop);
            ctx.CampRoleDefinitions.AddRange(lead, other);
            ctx.Camps.AddRange(Camp(camp, "moving-camp"), Camp(started, "started-camp"));
            var (last, current, startedSeason) = (Season(camp), Season(camp), Season(started));
            ctx.CampSeasons.AddRange(last, current, startedSeason);
            Hold(ctx, last, lead, Returning, First);
            Hold(ctx, current, lead, Returning, Second);
            Hold(ctx, current, lead, Newer, Second);
            Hold(ctx, current, lead, Erased, First);
            Hold(ctx, current, other, Workshop, Second);
            // Left the season, so no lead today and none after.
            Hold(ctx, last, lead, Former, First, CampMemberStatus.Removed);
            Hold(ctx, startedSeason, lead, Newer, First);
            await ctx.SaveChangesAsync(ct);
        }
        // This camp got a lead on the new version before the move ran.
        using (var scope = Factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IRoleWrite>()
                .AddCoordinatorAsync(new Owner("Camp", started), "started-camp", "Camp Lead", Joined, Joined, ct);
        }
        (await LeadsAsync(camp, ct)).Should().BeEquivalentTo([Returning, Newer, Erased]);
        (await LeadsAsync(started, ct)).Should().BeEquivalentTo([Joined, Newer]);

        await ApplyAsync(CampLeadsHandover.Key);

        (await LeadsAsync(camp, ct)).Should().BeEquivalentTo([Returning, Newer]);
        (await LeadsAsync(started, ct)).Should().BeEquivalentTo([Joined, Newer]);
        (await RoleAsync(camp)).Should().Be($"Camp Lead|camp-lead|2|None,None|false|true|{Returning}|0,{Newer}|1");
        (await RoleAsync(started)).Should().Be($"Camp Lead|camp-lead|2|None,None|false|true|{Joined}|0,{Newer}|1");
        await using (var ctx = await ContextAsync(ct))
        {
            (await ctx.CampRoleAssignments.Select(a => a.CampMember.UserId).ToListAsync(ct))
                .Should().BeEquivalentTo([Workshop, Former]);
        }
        (await ScalarAsync("""
            SELECT count(*)::text FROM audit_log_entries WHERE "Description" LIKE 'Moved into role ''Camp Lead'' on % from its seasons'
            """)).Should().Be("3");
        (await PendingFirstColumnAsync(CampLeadsHandover.Key)).Should().BeEmpty();
        (await ApplyAsync(CampLeadsHandover.Key)).Should().Be(0);
    }

    private Task SeedPeopleAsync() => ExecuteAsync($"""
        INSERT INTO users ("Id", "DisplayName", "State", "UserName", "CreatedAt", "PreferredLanguage", "EmailConfirmed", "PhoneNumberConfirmed",
            "TwoFactorEnabled", "LockoutEnabled", "AccessFailedCount")
        SELECT id, '', state, id::text, now(), 'en', false, false, false, false, 0
        FROM (VALUES ('{Returning}'::uuid, 'Active'), ('{Newer}', 'Active'), ('{Former}', 'Active'), ('{Erased}', 'Deleted'),
            ('{Workshop}', 'Active'), ('{Joined}', 'Active')) AS people(id, state);
        """);

    private static Camp Camp(Guid id, string slug) =>
        new() { Id = id, Slug = slug, ContactEmail = "camp@localhost", ContactPhone = "", CreatedByUserId = Returning };

    private static CampRoleDefinition Definition(CampSpecialRole role) => new()
    {
        Id = Guid.NewGuid(),
        Name = $"Moving {role}",
        Slug = $"moving-{role}",
        SlotCount = 5,
        SpecialRole = role,
        CreatedAt = First,
        UpdatedAt = First,
    };

    private static CampSeason Season(Guid campId) => new()
    {
        Id = Guid.NewGuid(),
        CampId = campId,
        EventSettingsId = Guid.NewGuid(),
        Name = "Moving camp",
        BlurbLong = "",
        BlurbShort = "",
        Languages = "",
        Vibes = [],
        Status = CampSeasonStatus.Active,
        CreatedAt = First,
        UpdatedAt = First,
    };

    private static void Hold(CampsDbContext ctx, CampSeason season, CampRoleDefinition role, Guid userId, Instant at,
        CampMemberStatus status = CampMemberStatus.Active)
    {
        var member = new CampMember { Id = Guid.NewGuid(), CampSeasonId = season.Id, UserId = userId, Status = status, RequestedAt = at };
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
    private async Task<IReadOnlyList<Guid>> LeadsAsync(Guid campId, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateScope();
        return [.. (await scope.ServiceProvider.GetRequiredService<CampLeads>().ListAsync(ct)).Where(l => l.CampId == campId).Select(l => l.UserId)];
    }

    private Task<string?> RoleAsync(Guid campId) => ScalarAsync($"""
        SELECT concat_ws('|', r."Name", r."Slug", r."SlotCount", r."Priorities", r."IsPublic"::text, r."IsCoordinator"::text,
            (SELECT string_agg(a."UserId" || '|' || a."Slot", ',' ORDER BY a."Slot") FROM role_assignments a WHERE a."RoleId" = r."Id"))
        FROM role_definitions r WHERE r."OwnerKind" = 'Camp' AND r."OwnerId" = '{campId}'
        """);
}
