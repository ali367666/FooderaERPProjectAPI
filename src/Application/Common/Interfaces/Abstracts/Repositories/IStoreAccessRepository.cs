namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStoreAccessRepository
{
    Task<List<int>> GetBranchIdsAsync(int companyId, int userId, CancellationToken ct);
    Task ReplaceBranchIdsAsync(int companyId, int userId, IReadOnlyCollection<int> branchIds, CancellationToken ct);
    Task<int?> GetWarehouseBranchAsync(int companyId, int warehouseId, CancellationToken ct);
    Task<List<int>> GetWarehouseIdsInBranchesAsync(int companyId, IReadOnlyCollection<int> branchIds, CancellationToken ct);
}
