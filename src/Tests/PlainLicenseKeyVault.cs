using Application.Common.Interfaces;

namespace Tests;

public class PlainLicenseKeyVault : ILicenseKeyVault
{
    public string Protect(string licenseKey) => licenseKey;

    public string? Unprotect(string storedKey) => storedKey;
}
