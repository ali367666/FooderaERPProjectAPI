using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;

namespace Application.StoreMode.Trade;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StorePurchasesHandlerBase
{
    protected readonly IStoreTradeRepository _trade;
    protected readonly IStoreRepository _store;

    protected StorePurchasesHandlerBase(IStoreTradeRepository trade, IStoreRepository store)
    {
        _trade = trade;
        _store = store;
    }

    protected static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    protected async Task<StorePurchaseResponse> MapAsync(StorePurchase p, CancellationToken ct)
    {
        var paid = (await _trade.GetPaidByPurchaseAsync(new[] { p.Id }, ct)).GetValueOrDefault(p.Id);
        var returns = await _trade.GetReturnsForPurchaseAsync(p.Id, ct);
        var returned = returns.Sum(r => r.Total);
        var returnedByLine = returns.SelectMany(r => r.Lines).GroupBy(l => l.StorePurchaseLineId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity));
        var names = await _store.GetUserNamesAsync(new[] { p.CreatedByUserId, p.ConfirmedByUserId }.OfType<int>(), ct);

        string? Name(int? id) => id is { } v && names.TryGetValue(v, out var n) ? n : null;

        return new StorePurchaseResponse
        {
            Id = p.Id,
            DocumentNo = p.DocumentNo,
            SupplierId = p.StoreSupplierId,
            SupplierName = p.StoreSupplier?.Name ?? string.Empty,
            WarehouseId = p.WarehouseId,
            WarehouseName = p.Warehouse?.Name ?? string.Empty,
            SupplierInvoiceNo = p.SupplierInvoiceNo,
            PurchaseDate = p.PurchaseDate,
            DueDate = p.DueDate,
            Status = p.Status,
            Note = p.Note,
            Total = p.Total,
            VatTotal = p.VatTotal,
            Paid = paid,
            Returned = returned,
            Outstanding = p.Status == StorePurchaseStatus.Confirmed ? Math.Max(0, p.Total - returned - paid) : 0m,
            CreatedAtUtc = p.CreatedAtUtc,
            CreatedByName = Name(p.CreatedByUserId),
            ConfirmedAtUtc = p.ConfirmedAtUtc,
            ConfirmedByName = Name(p.ConfirmedByUserId),
            CancelledAtUtc = p.CancelledAtUtc,
            CancelReason = p.CancelReason,
            Lines = p.Lines.OrderBy(l => l.Id).Select(l => new StorePurchaseLineResponse
            {
                Id = l.Id,
                ProductId = l.StoreProductId,
                ProductName = l.StoreProduct?.Name ?? string.Empty,
                TracksSerial = l.StoreProduct?.TracksSerial ?? false,
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountPercent = l.DiscountPercent,
                VatPercent = l.VatPercent,
                LineTotal = l.LineTotal,
                NetUnitCost = l.NetUnitCost,
                ReturnedQuantity = returnedByLine.GetValueOrDefault(l.Id),
                ReturnableQuantity = p.Status == StorePurchaseStatus.Confirmed ? l.Quantity - returnedByLine.GetValueOrDefault(l.Id) : 0m,
                SerialNumbers = (l.SerialNumbers ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
            }).ToList(),
            Returns = returns.Select(r => new StorePurchaseReturnResponse
            {
                Id = r.Id,
                DocumentNo = r.DocumentNo,
                CreatedAtUtc = r.CreatedAtUtc,
                Reason = r.Reason,
                Total = r.Total,
                Lines = r.Lines.Select(l => new StorePurchaseReturnLineResponse
                {
                    ProductName = l.ProductName,
                    Quantity = l.Quantity,
                    Amount = l.Amount,
                }).ToList(),
            }).ToList(),
        };
    }
}
