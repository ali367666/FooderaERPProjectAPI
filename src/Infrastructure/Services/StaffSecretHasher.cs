using System.Security.Cryptography;
using System.Text;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

public class StaffSecretHasher : IStaffSecretHasher
{
    public const string MasterKeyName = "staff-codes";
    public const string PairedKeyPurpose = "Sync.StaffKey.v1";

    private readonly AppDbContext _context;
    private readonly IDataProtector _master;
    private readonly IDataProtector _paired;
    private readonly Dictionary<int, byte[]> _keys = new();

    public StaffSecretHasher(AppDbContext context, IDataProtectionProvider protection)
    {
        _context = context;
        _master = protection.CreateProtector("Staff.MasterKey.v1");
        _paired = protection.CreateProtector(PairedKeyPurpose);
    }

    public async Task<string> HashAsync(int companyId, string value, CancellationToken cancellationToken)
    {
        var key = await CompanyKeyAsync(companyId, cancellationToken);
        var normalized = Encoding.UTF8.GetBytes(value.Trim().ToUpperInvariant());
        return StoredSecret.Prefix + Convert.ToHexString(HMACSHA256.HashData(key, normalized));
    }

    public async Task<string> ExportCompanyKeyAsync(int companyId, CancellationToken cancellationToken) =>
        Convert.ToBase64String(await CompanyKeyAsync(companyId, cancellationToken));

    private async Task<byte[]> CompanyKeyAsync(int companyId, CancellationToken cancellationToken)
    {
        if (_keys.TryGetValue(companyId, out var known))
            return known;

        // A paired server hashes with the cloud's key: the codes it holds were hashed there.
        var paired = await _context.SyncStates.AsNoTracking()
            .Where(x => x.CloudCompanyId == companyId)
            .Select(x => x.ProtectedStaffKey)
            .FirstOrDefaultAsync(cancellationToken);
        var key = paired is not null
            ? Convert.FromBase64String(_paired.Unprotect(paired))
            : HMACSHA256.HashData(await MasterKeyAsync(cancellationToken), Encoding.ASCII.GetBytes($"company:{companyId}"));

        return _keys[companyId] = key;
    }

    private async Task<byte[]> MasterKeyAsync(CancellationToken cancellationToken)
    {
        var stored = await _context.SecretKeys.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Name == MasterKeyName, cancellationToken);
        if (stored is null)
        {
            stored = new SecretKey
            {
                Name = MasterKeyName,
                ProtectedValue = _master.Protect(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)))
            };
            _context.SecretKeys.Add(stored);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return Convert.FromBase64String(_master.Unprotect(stored.ProtectedValue));
    }
}
