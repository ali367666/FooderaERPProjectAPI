using Domain.Entities;

namespace Application.Common.Interfaces;

/// <summary>
/// Whether a restaurant's own server may run. Decided by the signed key itself (signature, company and end date),
/// never by the date columns, which anyone with access to the database could change.
/// </summary>
public interface ILicenseKeyCheck
{
    Task<bool> IsValidAsync(CompanyLicense? license, CancellationToken cancellationToken);

    /// <summary>Whether this registered computer still holds a genuine key of its company.</summary>
    Task<bool> IsMonitorValidAsync(TrustedDevice device, CancellationToken cancellationToken);
}
