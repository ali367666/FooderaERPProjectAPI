namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStoreAccessRepository
{
    Task<List<int>> GetBranchIdsAsync(int companyId, int userId, CancellationToken ct);
    Task ReplaceBranchIdsAsync(int companyId, int userId, IReadOnlyCollection<int> branchIds, CancellationToken ct);
    Task<int?> GetWarehouseBranchAsync(int companyId, int warehouseId, CancellationToken ct);
    Task<List<int>> GetWarehouseIdsInBranchesAsync(int companyId, IReadOnlyCollection<int> branchIds, CancellationToken ct);
    /// <summary>The branch's own warehouses and the ones that belong to no branch.</summary>
    Task<List<int>> GetWarehouseIdsForBranchAsync(int companyId, int branchId, CancellationToken ct);
}
