namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface ICompanyPurgeRepository
{
    /// <summary>
    /// Deletes the company together with everything that belongs to it (branches, users, roles, documents, settings…).
    /// All or nothing: one transaction, so a failure leaves the company untouched.
    /// </summary>
    Task PurgeAsync(int companyId, CancellationToken ct);
}
