using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace Tests.Postgres;

/// <summary>One PostgreSQL container for all the tests that need a real database (ExecuteUpdate / ExecuteDelete paths).</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder().WithImage("postgres:16").Build();
    private string _connectionString = default!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        // FK checks are switched off for the session: a test only creates the rows it is about, not the whole graph behind them.
        _connectionString = _container.GetConnectionString() + ";Options=-c session_replication_role=replica";
        await using var db = NewContext();
        await db.Database.EnsureCreatedAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public AppDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connectionString).Options;
        return new PostgresAppDbContext(options);
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
