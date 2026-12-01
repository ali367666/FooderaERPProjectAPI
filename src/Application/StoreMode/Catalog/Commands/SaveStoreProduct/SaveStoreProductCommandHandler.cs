using Application.StoreMode.Catalog.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Catalog.Commands.SaveStoreProduct;

public class SaveStoreProductCommandHandler : IRequestHandler<SaveStoreProductCommand, StoreProductResponse>
{
    private readonly IStoreRepository _repository;
    private readonly IStoreTradeRepository _trade;
    private readonly ICurrentUserService _currentUser;

    public SaveStoreProductCommandHandler(
        IStoreRepository repository, IStoreTradeRepository trade, ICurrentUserService currentUser)
    {
        _repository = repository;
        _trade = trade;
        _currentUser = currentUser;
    }

    public async Task<StoreProductResponse> Handle(SaveStoreProductCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        if (string.IsNullOrWhiteSpace(dto.Name))
            throw new BadRequestException("Məhsulun adı boş ola bilməz.");
        if (!Enum.IsDefined(dto.Unit))
            throw new BadRequestException("Ölçü vahidi yanlışdır.");
        if (dto.PurchasePrice < 0 || dto.SalePrice < 0 || dto.WholesalePrice < 0)
            throw new BadRequestException("Qiymət mənfi ola bilməz.");
        if (dto.VatPercent is < 0 or > 100)
            throw new BadRequestException("ƏDV faizi 0 ilə 100 arasında olmalıdır.");
        if (dto.MinimumStock < 0)
            throw new BadRequestException("Minimum stok mənfi ola bilməz.");

        if (dto.CategoryId is { } categoryId && await _repository.GetCategoryAsync(categoryId, companyId, ct) is null)
            throw new BadRequestException("Kateqoriya tapılmadı.");

        var codes = (dto.Barcodes ?? new()).Select(c => c?.Trim() ?? "").Where(c => c.Length > 0).ToList();
        if (codes.Count != codes.Distinct().Count())
            throw new BadRequestException("Eyni barkod iki dəfə yazılıb.");

        var sku = string.IsNullOrWhiteSpace(dto.Sku) ? null : dto.Sku.Trim();

        StoreProduct product;
        if (command.Id is { } id)
        {
            product = await _repository.GetProductAsync(id, companyId, ct)
                ?? throw new NotFoundException("Məhsul tapılmadı.");
        }
        else
        {
            product = new StoreProduct { CompanyId = companyId, CreatedByUserId = _currentUser.UserId };
        }

        if (command.Id is not null && product.TracksSerial != dto.TracksSerial
            && await _repository.GetTotalQuantityAsync(companyId, product.Id, ct) != 0)
            throw new BadRequestException("Anbarda qalığı olan məhsulun IMEI/serial izləməsini dəyişmək olmaz; əvvəlcə stoku sıfırlayın.");

        foreach (var code in codes)
            if (await _repository.BarcodeTakenAsync(companyId, code, command.Id, ct))
                throw new BadRequestException($"\"{code}\" barkodu başqa məhsulda var.");
        if (sku is not null && await _repository.SkuTakenAsync(companyId, sku, command.Id, ct))
            throw new BadRequestException($"\"{sku}\" SKU-su başqa məhsulda var.");

        var oldSale = product.SalePrice;
        var oldPurchase = product.PurchasePrice;
        var oldWholesale = product.WholesalePrice;

        product.Name = dto.Name.Trim();
        product.Sku = sku;
        product.CategoryId = dto.CategoryId;
        product.Brand = string.IsNullOrWhiteSpace(dto.Brand) ? null : dto.Brand.Trim();
        product.Unit = dto.Unit;
        product.PurchasePrice = Math.Round(dto.PurchasePrice, 2, MidpointRounding.AwayFromZero);
        product.SalePrice = Math.Round(dto.SalePrice, 2, MidpointRounding.AwayFromZero);
        product.WholesalePrice = dto.WholesalePrice is { } w ? Math.Round(w, 2, MidpointRounding.AwayFromZero) : null;
        product.VatPercent = dto.VatPercent;
        if (dto.CampaignPrice is < 0)
            throw new BadRequestException("Kampaniya qiyməti mənfi ola bilməz.");
        if (dto.CampaignFromUtc is { } cf && dto.CampaignToUtc is { } ct2 && ct2 < cf)
            throw new BadRequestException("Kampaniyanın sonu başlanğıcdan əvvəl ola bilməz.");
        product.CampaignPrice = dto.CampaignPrice is { } cp ? Math.Round(cp, 2, MidpointRounding.AwayFromZero) : null;
        product.CampaignFromUtc = dto.CampaignPrice is null ? null : dto.CampaignFromUtc;
        product.CampaignToUtc = dto.CampaignPrice is null ? null : dto.CampaignToUtc;
        product.MinimumStock = dto.MinimumStock;
        product.TracksSerial = dto.TracksSerial;
        product.EarnsBonus = dto.EarnsBonus;
        product.ImageUrl = string.IsNullOrWhiteSpace(dto.ImageUrl) ? null : dto.ImageUrl.Trim();
        product.IsActive = dto.IsActive;

        // Every price change is kept: what it was, what it became, when and by whom.
        async Task Record(StorePriceType type, decimal? oldPrice, decimal? newPrice)
        {
            if (newPrice is null || oldPrice == newPrice) return;
            await _trade.AddPriceHistoryAsync(new StorePriceHistory
            {
                CompanyId = companyId,
                StoreProduct = product,
                PriceType = type,
                OldPrice = command.Id is null ? null : oldPrice,
                NewPrice = newPrice.Value,
                CreatedByUserId = _currentUser.UserId,
            }, ct);
        }
        await Record(StorePriceType.Sale, command.Id is null ? null : oldSale, product.SalePrice);
        await Record(StorePriceType.Purchase, command.Id is null ? null : oldPurchase, product.PurchasePrice);
        await Record(StorePriceType.Wholesale, command.Id is null ? null : oldWholesale, product.WholesalePrice);

        if (command.Id is null)
        {
            // A product with no stock history costs what it was bought for.
            product.AverageCost = product.PurchasePrice;
            await _repository.AddProductAsync(product, ct);
        }

        // Replace the codes: keep those still listed, drop the others, add the new ones.
        foreach (var gone in product.Barcodes.Where(b => !codes.Contains(b.Barcode)).ToList())
            product.Barcodes.Remove(gone);
        foreach (var code in codes.Where(c => product.Barcodes.All(b => b.Barcode != c)))
            product.Barcodes.Add(new StoreProductBarcode { CompanyId = companyId, Barcode = code, CreatedByUserId = _currentUser.UserId });
        foreach (var b in product.Barcodes)
            b.IsPrimary = codes.Count > 0 && b.Barcode == codes[0];

        await _repository.SaveChangesAsync(ct);
        return StoreProductMapper.ToResponse(product);
    }
}
