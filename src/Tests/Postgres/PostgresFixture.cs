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

    /// <summary>A context on a brand-new empty database of its own, so a test can run the migrations from nothing.</summary>
    public AppDbContext NewEmptyDatabase()
    {
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = $"db_{Guid.NewGuid():N}" };
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(builder.ConnectionString).Options);
    }

    /// <summary>The shared database with foreign keys enforced, for tests about what a delete may or may not leave behind.</summary>
    public AppDbContext NewStrictContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_container.GetConnectionString()).Options);

    public AppDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connectionString).Options;
        return new AppDbContext(options);
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
