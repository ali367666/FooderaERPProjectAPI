using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Commands.SaveStorePurchase;

public class SaveStorePurchaseCommandHandler : StorePurchasesHandlerBase, IRequestHandler<SaveStorePurchaseCommand, StorePurchaseResponse>
{
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public SaveStorePurchaseCommandHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(trade, store)
    {
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StorePurchaseResponse> Handle(SaveStorePurchaseCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        var supplier = await _trade.GetSupplierAsync(dto.SupplierId, companyId, ct)
            ?? throw new BadRequestException("Təchizatçı tapılmadı.");
        if (!supplier.IsActive)
            throw new BadRequestException("Bu təchizatçı aktiv deyil.");
        await _access.EnsureWarehouseAsync(dto.WarehouseId, ct);
        if (!await _store.WarehouseExistsAsync(companyId, dto.WarehouseId, ct))
            throw new BadRequestException("Anbar tapılmadı.");
        if (dto.Lines is null || dto.Lines.Count == 0)
            throw new BadRequestException("Alış ən azı bir sətir içərməlidir.");

        var products = (await _store.GetProductsByIdsAsync(companyId, dto.Lines.Select(l => l.ProductId).Distinct().ToList(), ct))
            .ToDictionary(p => p.Id);

        var lines = new List<StorePurchaseLine>();
        foreach (var l in dto.Lines)
        {
            if (!products.TryGetValue(l.ProductId, out var product))
                throw new BadRequestException("Sətirlərdəki məhsullardan biri tapılmadı.");
            if (l.Quantity <= 0)
                throw new BadRequestException($"\"{product.Name}\" üçün miqdar 0-dan böyük olmalıdır.");
            if (product.Unit == UnitOfMeasure.Piece && l.Quantity != Math.Floor(l.Quantity))
                throw new BadRequestException($"\"{product.Name}\" ədədlə alınır, miqdar tam olmalıdır.");
            if (l.UnitPrice < 0)
                throw new BadRequestException($"\"{product.Name}\" üçün qiymət mənfi ola bilməz.");
            if (l.DiscountPercent is < 0 or > 100)
                throw new BadRequestException($"\"{product.Name}\" üçün endirim faizi 0 ilə 100 arasında olmalıdır.");
            var vat = l.VatPercent ?? product.VatPercent ?? 0m;
            if (vat is < 0 or > 100)
                throw new BadRequestException($"\"{product.Name}\" üçün ƏDV faizi 0 ilə 100 arasında olmalıdır.");

            // Prices are as invoiced, before VAT; the line total is what is owed, VAT added.
            var netLine = R2(l.Quantity * l.UnitPrice * (1 - l.DiscountPercent / 100m));
            var serials = (l.SerialNumbers ?? new()).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            lines.Add(new StorePurchaseLine
            {
                StoreProductId = product.Id,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscountPercent,
                VatPercent = vat,
                LineTotal = R2(netLine * (1 + vat / 100m)),
                NetUnitCost = Math.Round(l.UnitPrice * (1 - l.DiscountPercent / 100m), 4, MidpointRounding.AwayFromZero),
                SerialNumbers = serials.Count == 0 ? null : string.Join(",", serials),
            });
        }

        StorePurchase purchase;
        if (command.Id is { } id)
        {
            purchase = await _trade.GetPurchaseAsync(id, companyId, ct) ?? throw new NotFoundException("Alış tapılmadı.");
            if (purchase.Status != StorePurchaseStatus.Draft)
                throw new BadRequestException("Yalnız qaralama (draft) alışı dəyişmək olar.");
            foreach (var old in purchase.Lines.ToList())
                _trade.RemovePurchaseLine(old);
            purchase.Lines.Clear();
        }
        else
        {
            purchase = new StorePurchase
            {
                CompanyId = companyId,
                DocumentNo = Guid.NewGuid().ToString("N"),
                CreatedByUserId = _currentUser.UserId,
            };
            await _trade.AddPurchaseAsync(purchase, ct);
        }

        purchase.StoreSupplierId = supplier.Id;
        purchase.WarehouseId = dto.WarehouseId;
        purchase.SupplierInvoiceNo = string.IsNullOrWhiteSpace(dto.SupplierInvoiceNo) ? null : dto.SupplierInvoiceNo.Trim();
        purchase.PurchaseDate = dto.PurchaseDate ?? DateTime.UtcNow;
        purchase.DueDate = dto.DueDate ?? purchase.PurchaseDate.AddDays(supplier.PaymentTermDays);
        purchase.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        foreach (var line in lines)
            purchase.Lines.Add(line);
        purchase.Total = lines.Sum(l => l.LineTotal);
        purchase.VatTotal = lines.Sum(l => l.LineTotal - R2(l.Quantity * l.UnitPrice * (1 - l.DiscountPercent / 100m)));

        await _trade.SaveChangesAsync(ct);
        if (command.Id is null)
        {
            purchase.DocumentNo = $"P-{purchase.Id:D7}";
            await _trade.SaveChangesAsync(ct);
        }

        var saved = await _trade.GetPurchaseAsync(purchase.Id, companyId, ct) ?? purchase;
        return await MapAsync(saved, ct);
    }
}
