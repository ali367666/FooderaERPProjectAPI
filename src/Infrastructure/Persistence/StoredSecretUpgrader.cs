using Application.Common.Helpers;
using Application.Common.Interfaces;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

/// <summary>
/// Turns secrets written by an earlier version as typed into their protected form. Finds nothing to do afterwards,
/// so it is safe at every start.
/// </summary>
public class StoredSecretUpgrader
{
    private const string PlainLicensePrefix = "FOODERA-";

    private readonly AppDbContext _context;
    private readonly IStaffSecretHasher _staff;
    private readonly ILicenseKeyVault _vault;

    public StoredSecretUpgrader(AppDbContext context, IStaffSecretHasher staff, ILicenseKeyVault vault)
    {
        _context = context;
        _staff = staff;
        _vault = vault;
    }

    public async Task UpgradeAsync(CancellationToken cancellationToken)
    {
        await UpgradeStaffAsync(cancellationToken);
        await UpgradeRefreshTokensAsync(cancellationToken);
        await UpgradeLicenseKeysAsync(cancellationToken);
    }

    private async Task UpgradeStaffAsync(CancellationToken cancellationToken)
    {
        var users = await _context.Users.AsNoTracking()
            .Where(x => (x.Code != null && !x.Code.StartsWith(StoredSecret.Prefix))
                        || (x.RfidCardId != null && !x.RfidCardId.StartsWith(StoredSecret.Prefix)))
            .Select(x => new { x.Id, x.CompanyId, x.Code, x.RfidCardId })
            .ToListAsync(cancellationToken);

        foreach (var user in users)
        {
            var code = await HashAsync(user.CompanyId, user.Code, cancellationToken);
            var card = await HashAsync(user.CompanyId, user.RfidCardId, cancellationToken);
            await _context.Users.Where(x => x.Id == user.Id).ExecuteUpdateAsync(
                s => s.SetProperty(x => x.Code, code).SetProperty(x => x.RfidCardId, card), cancellationToken);
        }
    }

    private async Task<string?> HashAsync(int companyId, string? value, CancellationToken cancellationToken) =>
        value is null || StoredSecret.IsHashed(value) ? value : await _staff.HashAsync(companyId, value, cancellationToken);

    private async Task UpgradeRefreshTokensAsync(CancellationToken cancellationToken)
    {
        var tokens = await _context.RefreshTokens.AsNoTracking()
            .Where(x => !x.Token.StartsWith(StoredSecret.Prefix))
            .Select(x => new { x.Id, x.Token })
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            var hash = SecretTokenHash.Of(token.Token);
            await _context.RefreshTokens.Where(x => x.Id == token.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Token, hash), cancellationToken);
        }
    }

    private async Task UpgradeLicenseKeysAsync(CancellationToken cancellationToken)
    {
        var licenses = await _context.CompanyLicenses.AsNoTracking()
            .Where(x => x.LicenseKey != null && x.LicenseKey.StartsWith(PlainLicensePrefix))
            .Select(x => new { x.Id, x.LicenseKey })
            .ToListAsync(cancellationToken);

        foreach (var license in licenses)
        {
            var stored = _vault.Protect(license.LicenseKey!);
            await _context.CompanyLicenses.Where(x => x.Id == license.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.LicenseKey, stored), cancellationToken);
        }
    }
}
