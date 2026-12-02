using Application.CompanyDataReset.Dtos.Response;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface ICompanyDataResetRepository
{
    Task<string?> GetCompanyNameAsync(int companyId, CancellationToken ct);
    Task<List<CompanyDataCountResponse>> CountOperationsAsync(int companyId, CancellationToken ct);
    Task<List<CompanyDataCountResponse>> CountCatalogsAsync(int companyId, CancellationToken ct);
    /// <summary>All or nothing: runs in one transaction and writes an audit log entry. Returns the deleted row counts.</summary>
    Task<List<CompanyDataCountResponse>> ResetAsync(int companyId, bool operations, bool catalogs, int? userId, CancellationToken ct);
}
