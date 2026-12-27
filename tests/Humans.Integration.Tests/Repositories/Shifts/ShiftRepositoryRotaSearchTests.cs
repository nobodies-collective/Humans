using Humans.Shifts.Data;
using Humans.Shifts.Domain;
using Humans.Teams.Data;
using Humans.Teams.Domain;
using AwesomeAssertions;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

using Humans.Shifts.Contracts;
namespace Humans.Integration.Tests.Repositories.Shifts;

/// <summary>
/// A rota with <c>IsVisibleToVolunteers = false</c> matches a text query only when the service asks for hidden
/// rotas, which it does for Shifts Admin and Admin.
/// </summary>
/// <remarks>
/// The filter is a Postgres <c>ILike</c> predicate, so it needs a real database. The by-GUID counterpart, which
/// deliberately skips the filter, is
/// <c>ShiftManagementServiceTests.SearchAsync_GuidQuery_ResolvesARotaHiddenFromVolunteers</c>.
/// </remarks>
public class ShiftRepositoryRotaSearchTests(HumansTestDatabase database)
    : IntegrationTestBase(database)
{
    [HumansFact]
    public async Task SearchRotasAsync_HiddenRota_FoundOnlyWhenAsked()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeamsDbContext>();
        var shiftsDb = scope.ServiceProvider.GetRequiredService<ShiftsDbContext>();
        var sut = scope.ServiceProvider.GetRequiredService<IShiftManagementRepository>();

        var es = await SeedActiveEventAsync(shiftsDb);
        var team = await SeedTeamAsync(db);
        var token = $"Kitchen{Guid.NewGuid():N}";
        await SeedRotaAsync(shiftsDb, es, team, $"{token} Prep", visibleToVolunteers: true);
        await SeedRotaAsync(shiftsDb, es, team, $"{token} Admin", visibleToVolunteers: false);

        var visible = await sut.SearchRotasAsync(token, es.Id, includeHidden: false);
        var all = await sut.SearchRotasAsync(token, es.Id, includeHidden: true);

        visible.Select(r => r.Name).Should().Equal($"{token} Prep");
        all.Select(r => r.Name).Should().BeEquivalentTo($"{token} Prep", $"{token} Admin");
    }

    [HumansFact]
    public async Task SearchRotasAsync_GivenEvent_IgnoresCase()
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TeamsDbContext>();
        var shiftsDb = scope.ServiceProvider.GetRequiredService<ShiftsDbContext>();
        var sut = scope.ServiceProvider.GetRequiredService<IShiftManagementRepository>();

        var es = await SeedActiveEventAsync(shiftsDb);
        var otherEvent = await SeedActiveEventAsync(shiftsDb);
        var team = await SeedTeamAsync(db);
        var token = $"Gate{Guid.NewGuid():N}";
        await SeedRotaAsync(shiftsDb, es, team, $"{token} Crew", visibleToVolunteers: true);
        await SeedRotaAsync(shiftsDb, otherEvent, team, $"{token} Crew", visibleToVolunteers: true);

        var hits = await sut.SearchRotasAsync(
            token.ToUpperInvariant(), es.Id, includeHidden: false);

        hits.Should().ContainSingle().Which.EventSettingsId.Should().Be(es.Id);
    }

    private static async Task<EventSettings> SeedActiveEventAsync(ShiftsDbContext shiftsDb)
    {
        var now = SystemClock.Instance.GetCurrentInstant();
        var es = new EventSettings
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        shiftsDb.EventSettings.Add(es);
        await shiftsDb.SaveChangesAsync();
        return es;
    }

    private static async Task<Team> SeedTeamAsync(TeamsDbContext db)
    {
        var now = SystemClock.Instance.GetCurrentInstant();
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = $"RotaSearch Team {Guid.NewGuid():N}",
            Slug = $"rotasearch-{Guid.NewGuid():N}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team;
    }

    private static async Task SeedRotaAsync(
        ShiftsDbContext shiftsDb, EventSettings es, Team team, string name, bool visibleToVolunteers)
    {
        var now = SystemClock.Instance.GetCurrentInstant();
        shiftsDb.Rotas.Add(new Rota
        {
            Id = Guid.NewGuid(),
            EventSettingsId = es.Id,
            TeamId = team.Id,
            Name = name,
            Priority = ShiftPriority.Normal,
            Policy = SignupPolicy.Public,
            Period = RotaPeriod.Event,
            IsVisibleToVolunteers = visibleToVolunteers,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await shiftsDb.SaveChangesAsync();
    }
}
