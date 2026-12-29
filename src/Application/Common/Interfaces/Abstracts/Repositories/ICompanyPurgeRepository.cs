namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface ICompanyPurgeRepository
{
    /// <summary>
    /// Deletes the company together with everything that belongs to it (branches, users, roles, documents, settings…).
    /// All or nothing: one transaction, so a failure leaves the company untouched.
    /// </summary>
    Task PurgeAsync(int companyId, CancellationToken ct);

    /// <summary>
    /// Removes everything of the company except the company itself, its licence and payments, its main branch, its connected
    /// restaurant servers, the audit log, the platform's account and the given user. Marks the reset for the restaurant servers.
    /// </summary>
    Task ResetToNewAsync(int companyId, int? keepUserId, CancellationToken ct);
}
