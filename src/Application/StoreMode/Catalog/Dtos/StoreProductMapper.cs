using Application.StoreMode.Dtos.Response;
using Domain.Entities.StoreMode;

namespace Application.StoreMode.Catalog.Dtos;

internal static class StoreProductMapper
{
    public static StoreProductResponse ToResponse(StoreProduct p, decimal? stock = null)
    {
        var codes = p.Barcodes.OrderByDescending(b => b.IsPrimary).ThenBy(b => b.Id).Select(b => b.Barcode).ToList();
        return new StoreProductResponse
        {
            Id = p.Id,
            Name = p.Name,
            Sku = p.Sku,
            PrimaryBarcode = codes.FirstOrDefault(),
            Barcodes = codes,
            CategoryId = p.CategoryId,
            CategoryName = p.Category?.Name,
            Brand = p.Brand,
            Unit = p.Unit,
            PurchasePrice = p.PurchasePrice,
            SalePrice = p.SalePrice,
            WholesalePrice = p.WholesalePrice,
            CampaignPrice = p.CampaignPrice,
            CampaignFromUtc = p.CampaignFromUtc,
            CampaignToUtc = p.CampaignToUtc,
            EffectivePrice = p.EffectivePrice(DateTime.UtcNow),
            VatPercent = p.VatPercent,
            AverageCost = p.AverageCost,
            MinimumStock = p.MinimumStock,
            TracksSerial = p.TracksSerial,
            EarnsBonus = p.EarnsBonus,
            ImageUrl = p.ImageUrl,
            IsActive = p.IsActive,
            Stock = stock,
        };
    }
}
