using System.Security.Cryptography;
using Application.Common.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace Infrastructure.Services;

public class LicenseKeyVault : ILicenseKeyVault
{
    private readonly IDataProtector _protector;

    public LicenseKeyVault(IDataProtectionProvider protection)
    {
        _protector = protection.CreateProtector("License.Key.v1");
    }

    public string Protect(string licenseKey) => _protector.Protect(licenseKey);

    public string? Unprotect(string storedKey)
    {
        try
        {
            return _protector.Unprotect(storedKey);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
