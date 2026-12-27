using AwesomeAssertions;
using Humans.Base.Interfaces;
using Humans.Camps.Contracts;
using Humans.Camps.Data;
using Humans.Camps.Domain;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Npgsql;
using Xunit;

namespace Humans.Integration.Tests.Services;

/// <summary>
/// The camp lead move against the real tables, run the way the Apply button runs it. Start-up runs the same statement
/// on other deployments once it is retired.
/// </summary>
public class CampLeadsHandoverTests(HumansTestDatabase database) : IntegrationTestBase(database)
{
    private static readonly Instant First = Instant.FromUtc(2025, 1, 1, 0, 0);
    private static readonly Instant Later = Instant.FromUtc(2026, 1, 1, 0, 0);

    [HumansFact(Timeout = 180000)]
    public async Task Apply_SeasonLeads_MovesEachPersonToTheCampOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        var (camp, returning, newer, former, workshop) =
            (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using (var ctx = await ContextAsync(ct))
        {
            var lead = Definition(CampSpecialRole.Lead);
            var other = Definition(CampSpecialRole.Workshop);
            ctx.CampRoleDefinitions.AddRange(lead, other);
            ctx.Camps.Add(new Camp { Id = camp, Slug = "moving-camp", ContactEmail = "camp@localhost", ContactPhone = "", CreatedByUserId = returning });
            var (last, current) = (Season(camp), Season(camp));
            ctx.CampSeasons.AddRange(last, current);
            Hold(ctx, last, lead, returning, First);
            Hold(ctx, current, lead, returning, Later);
            Hold(ctx, current, lead, newer, Later);
            Hold(ctx, current, other, workshop, Later);
            // Left the season, so no lead today and none after.
            Hold(ctx, last, lead, former, First, CampMemberStatus.Removed);
            await ctx.SaveChangesAsync(ct);
        }
        (await LeadsAsync(ct)).Should().BeEquivalentTo([(camp, returning, First), (camp, newer, Later)]);

        (await PendingAsync(ct)).Should().BeEquivalentTo([(returning.ToString(), "2"), (newer.ToString(), "1")]);
        (await ApplyAsync(ct)).Should().Be(2);

        (await LeadsAsync(ct)).Should().BeEquivalentTo([(camp, returning, First), (camp, newer, Later)]);
        await using (var ctx = await ContextAsync(ct))
        {
            (await ctx.CampLeads.CountAsync(ct)).Should().Be(2);
            (await ctx.CampRoleAssignments.Select(a => a.CampMember.UserId).ToListAsync(ct))
                .Should().BeEquivalentTo([workshop, former]);
        }
        (await AuditCountAsync(ct)).Should().Be(2);
        (await PendingAsync(ct)).Should().BeEmpty();
        (await ApplyAsync(ct)).Should().Be(0);
    }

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

    private async Task<IReadOnlyList<(Guid CampId, Guid UserId, Instant AssignedAt)>> LeadsAsync(CancellationToken ct) =>
        [.. (await new CampRepository(Factory.Services.GetRequiredService<IDbContextFactory<CampsDbContext>>()).GetLeadsAsync(ct))
            .Select(l => (l.CampId, l.UserId, l.AssignedAt))];

    private static Backfill Move(IServiceProvider services) => services.GetServices<ISectionHandovers>()
        .SelectMany(s => s.Handovers())
        .Single(h => string.Equals(h.Key, CampLeadsHandover.Key, StringComparison.Ordinal))
        .AsBackfill();

    private async Task<IReadOnlyList<(string Lead, string Seasons)>> PendingAsync(CancellationToken ct)
    {
        using var scope = Factory.Services.CreateScope();
        var status = await Move(scope.ServiceProvider).Status(scope.ServiceProvider, ct);
        return [.. status.PendingRows.Select(row => (row[2], row[3]))];
    }

    private async Task<int> ApplyAsync(CancellationToken ct)
    {
        var admin = await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);
        using var scope = Factory.Services.CreateScope();
        return await Move(scope.ServiceProvider).Apply(scope.ServiceProvider, admin, ct);
    }

    private async Task<long> AuditCountAsync(CancellationToken ct)
    {
        await using var command = Factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("""
            SELECT count(*) FROM audit_log_entries
            WHERE "Action" = 'CampRoleAssigned' AND "Description" = 'Moved a lead of moving-camp from its seasons to the camp'
            """);
        return (long)(await command.ExecuteScalarAsync(ct))!;
    }
}
