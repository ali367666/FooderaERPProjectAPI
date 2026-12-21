namespace Application.Common.Interfaces;

/// <summary>Licence keys are stored encrypted with the installation's data protection keys.</summary>
public interface ILicenseKeyVault
{
    string Protect(string licenseKey);

    /// <summary>Null when the stored text was not written by this installation.</summary>
    string? Unprotect(string storedKey);
}
