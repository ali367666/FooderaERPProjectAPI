using Application.StoreMode.Pricing.Dtos.Response;

namespace Application.StoreMode.Pricing.Dtos.Request;

public class SaveStoreBranchPricesRequest
{
    /// <summary>The full list for the product; a branch not listed uses the normal sale price.</summary>
    public List<StoreBranchPriceItem> Prices { get; set; } = new();
}
