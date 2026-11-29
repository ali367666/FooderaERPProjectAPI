namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>The parts of a company's own mail account that need the server: keeping its password secret and sending.</summary>
public interface ICompanyEmailService
{
    /// <summary>Encrypts an App Password for storage.</summary>
    string Protect(string password);

    /// <summary>Sends a test letter from the company's saved account.</summary>
    Task SendTestAsync(int companyId, string to, CancellationToken cancellationToken);
}
