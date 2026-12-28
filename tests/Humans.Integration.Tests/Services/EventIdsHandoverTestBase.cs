using Humans.Base.Hosting;
using Humans.Base.Interfaces;
using Humans.Integration.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;

namespace Humans.Integration.Tests.Services;

/// <summary>
/// Runs an event-ids handover the way start-up runs it on an older deployment: the section still has its year columns,
/// start-up gives every row without an event the live event closest to its year, and only then drops the years.
/// </summary>
public abstract class EventIdsHandoverTestBase(HumansTestDatabase database) : IntegrationTestBase(database)
{
    // Far-future years, clear of anything the dev seed holds.
    protected const int Year = 2091;
    protected const int DeletedOnlyYear = 2092;
    protected const int NoEventYear = 2099;

    private const string EmptyJson = "{}";

    protected static readonly Guid Earliest = Guid.NewGuid();
    protected static readonly Guid Later = Guid.NewGuid();
    private static readonly Guid Withdrawn = Guid.NewGuid();
    private static readonly Guid WithdrawnOnly = Guid.NewGuid();

    /// <summary>
    /// Takes the section back to the migration before its year drop, then seeds the events.
    /// </summary>
    protected async Task RevertDropAsync<TContext>(string key) where TContext : DbContext
    {
        using (var scope = Factory.Services.CreateScope())
        {
            var drop = HandoverOf(scope.ServiceProvider, key).Before!.Migration;
            var db = scope.ServiceProvider.GetRequiredService<TContext>();
            var previous = db.Database.GetMigrations().TakeWhile(m => !string.Equals(m, drop, StringComparison.Ordinal)).Last();
            await db.GetService<IMigrator>().MigrateAsync(previous, TestContext.Current.CancellationToken);
        }

        await SeedEventsAsync();
    }

    /// <summary>
    /// Two live events in <see cref="Year"/> and an earlier deleted one, which must lose, and one deleted event in
    /// <see cref="DeletedOnlyYear"/>.
    /// </summary>
    protected Task SeedEventsAsync() => ExecuteAsync($"""
        INSERT INTO settings_events ("Id", "EventName", "Year", "TimeZoneId", "GateOpeningDate", "BuildStartOffset",
            "EventEndOffset", "StrikeEndOffset", "EarlyEntryCapacity", "Status", "CreatedAt", "UpdatedAt") VALUES
            ('{Later}', 'Burn {Year} B', {Year}, 'Europe/Madrid', '{Year}-08-01', -7, 6, 9, '{EmptyJson}', 'Inactive', now(), now()),
            ('{Earliest}', 'Burn {Year} A', {Year}, 'Europe/Madrid', '{Year}-07-01', -7, 6, 9, '{EmptyJson}', 'Inactive', now(), now()),
            ('{Withdrawn}', 'Burn {Year} withdrawn', {Year}, 'Europe/Madrid', '{Year}-06-01', -7, 6, 9, '{EmptyJson}', 'Deleted', now(), now()),
            ('{WithdrawnOnly}', 'Burn {DeletedOnlyYear}', {DeletedOnlyYear}, 'Europe/Madrid', '{DeletedOnlyYear}-07-01', -7, 6, 9, '{EmptyJson}', 'Deleted', now(), now());
        """);

    /// <summary>Runs start-up's database step again on the same database: migrations, held drops and handovers.</summary>
    protected Task RestartAsync() => Factory.Services.GetServices<IHostedService>()
        .OfType<DatabaseMigrationHostedService>()
        .Single()
        .StartingAsync(TestContext.Current.CancellationToken);

    /// <summary>Runs the handover the way the Apply button does.</summary>
    protected async Task<int> ApplyAsync(string key)
    {
        var ct = TestContext.Current.CancellationToken;
        var admin = await Factory.SignInAsFullyOnboardedAsync(Client, DevPersona.Admin);
        using var scope = Factory.Services.CreateScope();
        ActAs(scope.ServiceProvider, admin);
        return await HandoverOf(scope.ServiceProvider, key).AsBackfill().Apply(scope.ServiceProvider, ct);
    }

    protected async Task<IReadOnlyList<string>> PendingFirstColumnAsync(string key)
    {
        using var scope = Factory.Services.CreateScope();
        var status = await HandoverOf(scope.ServiceProvider, key).AsBackfill()
            .Status(scope.ServiceProvider, TestContext.Current.CancellationToken);
        return [.. status.PendingRows.Select(r => r[0])];
    }

    private static Handover HandoverOf(IServiceProvider services, string key) => services.GetServices<ISectionHandovers>()
        .SelectMany(s => s.Handovers())
        .Single(h => string.Equals(h.Key, key, StringComparison.Ordinal));

    protected Task<string?> EventIdAsync(string table, string idColumn, Guid id) =>
        ScalarAsync($"""SELECT "EventSettingsId"::text FROM {table} WHERE "{idColumn}" = '{id}'""");

    protected Task<string?> AuditAsync(string action, Guid subject) =>
        ScalarAsync($"""SELECT "Description" FROM audit_log_entries WHERE "Action" = '{action}' AND "SubjectId" = '{subject}'""");

    /// <summary>The section's leftover year columns and optional event ids, as <c>table.column</c>; null when none.</summary>
    protected Task<string?> LeftoversAsync(params string[] tables) => ScalarAsync($"""
        SELECT string_agg(table_name || '.' || column_name, ', ')
        FROM information_schema.columns
        WHERE table_name IN ({string.Join(", ", tables.Select(t => $"'{t}'"))})
            AND (column_name = 'Year' OR (column_name = 'EventSettingsId' AND is_nullable = 'YES'))
        """);

    protected async Task ExecuteAsync(string sql)
    {
        await using var command = Factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    protected async Task<string?> ScalarAsync(string sql)
    {
        await using var command = Factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand(sql);
        return await command.ExecuteScalarAsync(TestContext.Current.CancellationToken) as string;
    }
}
