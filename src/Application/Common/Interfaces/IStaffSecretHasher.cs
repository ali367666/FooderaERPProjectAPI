namespace Application.Common.Interfaces;

/// <summary>
/// Staff codes and card numbers are stored only as keyed hashes. The key is per company and is not readable from the
/// database, so a copy of the database does not give away a code even though codes are short.
/// </summary>
public interface IStaffSecretHasher
{
    /// <summary>The stored form of a code or card number. Letter case does not matter.</summary>
    Task<string> HashAsync(int companyId, string value, CancellationToken cancellationToken);

    /// <summary>A form of the code that <see cref="RevealAsync"/> turns back into the code.</summary>
    Task<string> ProtectAsync(int companyId, string value, CancellationToken cancellationToken);

    /// <summary>Null when the stored form was made with another key or is damaged.</summary>
    Task<string?> RevealAsync(int companyId, string stored, CancellationToken cancellationToken);

    /// <summary>Given to the restaurant's server when it pairs, so that it reads the codes it downloads.</summary>
    Task<string> ExportCompanyKeyAsync(int companyId, CancellationToken cancellationToken);
}
