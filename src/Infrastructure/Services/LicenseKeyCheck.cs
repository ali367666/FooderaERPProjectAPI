using Application.Common.Interfaces;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services;

public class LicenseKeyCheck : ILicenseKeyCheck
{
    private readonly AppDbContext _context;
    private readonly ILicenseKeyVault _vault;
    private readonly ILicenseKeyService _keys;

    public LicenseKeyCheck(AppDbContext context, ILicenseKeyVault vault, ILicenseKeyService keys)
    {
        _context = context;
        _vault = vault;
        _keys = keys;
    }

    public async Task<bool> IsValidAsync(CompanyLicense? license, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(license?.LicenseKey) || _vault.Unprotect(license.LicenseKey) is not { } key)
            return false;

        var payload = _keys.Verify(key);
        if (payload is null || payload.ExpiresAtUtc <= DateTime.UtcNow)
            return false;

        // A genuine key of another company is no licence for this one.
        return await IsCompanyAsync(license.CompanyId, payload.CompanyCode, cancellationToken);
    }

    public async Task<bool> IsMonitorValidAsync(TrustedDevice device, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(device.ProtectedMonitorKey) || _vault.Unprotect(device.ProtectedMonitorKey) is not { } key)
            return false;

        var payload = _keys.VerifyMonitor(key);
        return payload is not null && payload.KeyId == device.MonitorKeyId
               && await IsCompanyAsync(device.CompanyId, payload.CompanyCode, cancellationToken);
    }

    private async Task<bool> IsCompanyAsync(int companyId, string code, CancellationToken cancellationToken)
    {
        var own = await _context.Companies.AsNoTracking()
            .Where(x => x.Id == companyId)
            .Select(x => x.CompanyCode)
            .FirstOrDefaultAsync(cancellationToken);
        return string.Equals(own, code, StringComparison.OrdinalIgnoreCase);
    }
}
