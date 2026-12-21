using Application.Common.Interfaces;
using Domain.Entities;

namespace Tests;

/// <summary>Goes by the date column, for tests of what happens around a valid or expired key.</summary>
public class DateLicenseKeyCheck : ILicenseKeyCheck
{
    public Task<bool> IsValidAsync(CompanyLicense? license, CancellationToken cancellationToken) =>
        Task.FromResult(license?.IsLicenseKeyValid(DateTime.UtcNow) ?? false);

    public Task<bool> IsMonitorValidAsync(TrustedDevice device, CancellationToken cancellationToken) => Task.FromResult(true);
}
