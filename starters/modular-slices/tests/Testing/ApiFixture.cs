using Npgsql;
using Respawn;
using Respawn.Graph;
using Testcontainers.PostgreSql;
using Xunit;

namespace ModularSlices.Testing;

/// <summary>
/// One PostgreSQL container and one API per test assembly (registered with [assembly: AssemblyFixture]).
/// Tests reset the data, never the container.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private Respawner? respawner;

    public ApiFactory Factory { get; private set; } = null!;

    public string ConnectionString => postgres.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await postgres.StartAsync();
        Factory = new ApiFactory(ConnectionString);
        await Factory.MigrateAsync();   // same code path as the Migrator host

        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        var schemas = Factory.ModuleSchemas;
        respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = schemas,
            TablesToIgnore = [.. schemas.Select(schema => new Table(schema, "__ef_migrations"))],
        });
    }

    /// <summary>Empties every module table. Call at the start of each test.</summary>
    public async Task ResetAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await respawner!.ResetAsync(connection);
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await postgres.DisposeAsync();
    }
}
