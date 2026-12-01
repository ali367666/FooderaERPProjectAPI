using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;

namespace Application.StoreMode.Pricing;

/// <summary>
/// The price list per branch. What the till charges: the running campaign price if there is one, otherwise the branch's own
/// price for the product if it has one, otherwise the product's normal sale price.
/// </summary>
public sealed class StorePricingService
{
    private readonly IStorePricingRepository _repository;
    private readonly IStoreAccessRepository _access;
    private readonly ICurrentUserService _currentUser;

    public StorePricingService(IStorePricingRepository repository, IStoreAccessRepository access, ICurrentUserService currentUser)
    {
        _repository = repository;
        _access = access;
        _currentUser = currentUser;
    }

    public static decimal Effective(decimal salePrice, decimal? campaignPrice, DateTime? from, DateTime? to, decimal? branchPrice, DateTime nowUtc)
        => campaignPrice is { } c && (from is null || from <= nowUtc) && (to is null || to >= nowUtc) ? c : branchPrice ?? salePrice;

    public Task<Dictionary<int, decimal>> BranchPricesAsync(int branchId, IReadOnlyCollection<int> productIds, CancellationToken ct)
        => _repository.GetBranchPricesAsync(_currentUser.CompanyId, branchId, productIds, ct);

    /// <summary>Sets <c>EffectivePrice</c> on the products as the till of this warehouse's branch would charge them.</summary>
    public async Task ApplyAsync(IReadOnlyCollection<StoreProductResponse> items, int? warehouseId, CancellationToken ct)
    {
        Dictionary<int, decimal>? branch = null;
        if (warehouseId is { } wid && items.Count > 0
            && await _access.GetWarehouseBranchAsync(_currentUser.CompanyId, wid, ct) is { } branchId)
            branch = await BranchPricesAsync(branchId, items.Select(i => i.Id).ToList(), ct);

        var now = DateTime.UtcNow;
        foreach (var i in items)
            i.EffectivePrice = Effective(i.SalePrice, i.CampaignPrice, i.CampaignFromUtc, i.CampaignToUtc, branch?.GetValueOrDefault(i.Id) is { } p and > 0 ? p : null, now);
    }
}
