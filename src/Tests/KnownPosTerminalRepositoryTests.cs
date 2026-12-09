using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

public class KnownPosTerminalRepositoryTests
{
    private readonly string _database = Guid.NewGuid().ToString();

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_database).Options);

    [Fact]
    public async Task A_remembered_terminal_is_still_known_after_a_restart()
    {
        await new KnownPosTerminalRepository(Db()).RememberAsync(1, "kassa-1", 9, default);

        // A new context stands for the restarted server: nothing is left in memory.
        var after = new KnownPosTerminalRepository(Db());

        Assert.True(await after.IsKnownAsync(1, "kassa-1", default));
        Assert.False(await after.IsKnownAsync(2, "kassa-1", default));
        Assert.False(await after.IsKnownAsync(1, "kassa-2", default));
    }

    [Fact]
    public async Task Signing_in_again_does_not_add_a_second_row()
    {
        var repository = new KnownPosTerminalRepository(Db());

        await repository.RememberAsync(1, "kassa-1", 9, default);
        await repository.RememberAsync(1, "kassa-1", 9, default);

        Assert.Equal(1, await Db().KnownPosTerminals.CountAsync());
    }

    [Fact]
    public async Task A_terminal_unused_for_a_month_is_a_stranger_until_it_signs_in_again()
    {
        await new KnownPosTerminalRepository(Db()).RememberAsync(1, "kassa-1", 9, default);
        var db = Db();
        (await db.KnownPosTerminals.SingleAsync()).LastSignInAtUtc = DateTime.UtcNow.AddDays(-31);
        await db.SaveChangesAsync();

        var repository = new KnownPosTerminalRepository(Db());
        Assert.False(await repository.IsKnownAsync(1, "kassa-1", default));

        await repository.RememberAsync(1, "kassa-1", 9, default);
        Assert.True(await repository.IsKnownAsync(1, "kassa-1", default));
    }
}
