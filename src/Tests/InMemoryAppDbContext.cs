using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Tests;

/// <summary>
/// The test database for everything that does not need a real server. The stock balance's row version is PostgreSQL's
/// <c>xmin</c> in production; here it is a plain number that stays 0, so tests must not set <c>RowVersion</c> themselves.
/// Concurrency itself is tested against a real PostgreSQL (see the Postgres folder).
/// </summary>
public sealed class InMemoryAppDbContext : AppDbContext
{
    public InMemoryAppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }
}
