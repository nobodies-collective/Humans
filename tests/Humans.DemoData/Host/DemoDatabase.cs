using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Humans.DemoData.Host;

/// <summary>
/// The demo's own Postgres, reachable only from this machine. There is no way to name another database, so the demo
/// can never fill a real one.
/// </summary>
internal sealed class DemoDatabase : IAsyncDisposable
{
    private const string Filled = "humans";
    private const string Filling = "humans_filling";

    private readonly PostgreSqlContainer _container;

    private DemoDatabase(string? volume)
    {
        var builder = new PostgreSqlBuilder("postgres:16-alpine")
            .WithDatabase("postgres")
            .WithLogger(NullLogger.Instance)
            .WithCreateParameterModifier(container =>
            {
                var ports = container.HostConfig?.PortBindings ?? throw new InvalidOperationException("No Postgres port binding.");
                foreach (var binding in ports.Values.SelectMany(b => b))
                    binding.HostIP = IPAddress.Loopback.ToString();
            });
        _container = (volume is null ? builder : builder.WithVolumeMount(volume, "/var/lib/postgresql/data")).Build();
    }

    public string ConnectionString => ConnectionStringFor(Filled);

    public string FillingConnectionString => ConnectionStringFor(Filling);

    /// <summary>Data on a <paramref name="volume"/> is kept between runs; without one it goes when the demo stops.</summary>
    public static async Task<DemoDatabase> StartAsync(string? volume)
    {
        var database = new DemoDatabase(volume);
        try
        {
            await database._container.StartAsync();
            return database;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    /// <summary>False also when an earlier fill was cut off: only a finished one gets the final name.</summary>
    public async Task<bool> IsFilledAsync() =>
        await ExecuteAsync($"SELECT count(*) FROM pg_database WHERE datname = '{Filled}'") is 1L;

    public async Task StartFillingAsync()
    {
        await ExecuteAsync($"DROP DATABASE IF EXISTS {Filled} WITH (FORCE)");
        await ExecuteAsync($"DROP DATABASE IF EXISTS {Filling} WITH (FORCE)");
        await ExecuteAsync($"CREATE DATABASE {Filling}");
    }

    public async Task FinishFillingAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await ExecuteAsync($"ALTER DATABASE {Filling} RENAME TO {Filled}");
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private string ConnectionStringFor(string database) =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = database }.ConnectionString;

    private async Task<object?> ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionStringFor("postgres"));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }
}
