namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IStorePricingRepository
{
    Task<Dictionary<int, decimal>> GetBranchPricesAsync(int companyId, int branchId, IReadOnlyCollection<int> productIds, CancellationToken ct);
    Task<List<(int BranchId, decimal SalePrice)>> GetProductBranchPricesAsync(int companyId, int productId, CancellationToken ct);
    Task ReplaceProductBranchPricesAsync(int companyId, int productId, IReadOnlyCollection<(int BranchId, decimal SalePrice)> prices, CancellationToken ct);
}
