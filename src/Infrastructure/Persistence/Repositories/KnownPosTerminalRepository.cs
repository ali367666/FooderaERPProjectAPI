using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public sealed class KnownPosTerminalRepository : IKnownPosTerminalRepository
{
    /// <summary>A device unused for this long is a stranger again.</summary>
    private static readonly TimeSpan KnownFor = TimeSpan.FromDays(30);

    private readonly AppDbContext _db;

    public KnownPosTerminalRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<bool> IsKnownAsync(int companyId, string terminalId, CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow - KnownFor;
        return _db.KnownPosTerminals.AnyAsync(
            x => x.CompanyId == companyId && x.TerminalId == terminalId && x.LastSignInAtUtc >= since,
            cancellationToken);
    }

    public async Task RememberAsync(int companyId, string terminalId, int userId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var terminal = await _db.KnownPosTerminals.FirstOrDefaultAsync(
            x => x.CompanyId == companyId && x.TerminalId == terminalId, cancellationToken);

        if (terminal is null)
        {
            _db.KnownPosTerminals.Add(new KnownPosTerminal
            {
                CompanyId = companyId,
                TerminalId = terminalId,
                LastSignInAtUtc = now,
                CreatedAtUtc = now,
                CreatedByUserId = userId,
            });
        }
        else if (now - terminal.LastSignInAtUtc >= TimeSpan.FromDays(1))
        {
            // Once a day is enough: cashiers sign in many times a shift.
            terminal.LastSignInAtUtc = now;
            terminal.LastModifiedAtUtc = now;
            terminal.LastModifiedByUserId = userId;
        }
        else
        {
            return;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
