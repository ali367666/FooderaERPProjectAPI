using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;

namespace Application.StoreMode.WarehouseOps;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreInventoryHandlerBase
{
    protected readonly IStoreRepository _store;

    protected StoreInventoryHandlerBase(IStoreRepository store)
    {
        _store = store;
    }

    protected static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    protected async Task<StoreInventoryResponse> MapAsync(StoreInventory inv, bool includeLines, CancellationToken ct)
    {
        var names = await _store.GetUserNamesAsync(new[] { inv.ConfirmedByUserId }.OfType<int>(), ct);
        var confirmed = inv.Status == StoreInventoryStatus.Confirmed;

        // While counting the difference is live; once confirmed it is the fixed figure.
        decimal Diff(StoreInventoryLine l) => confirmed ? l.Difference : (l.CountedQuantity is { } c ? c - l.ExpectedQuantity : 0m);

        // The list loads the lines without their products (it only needs the counts), so the names are used only when the lines are shown.
        var lines = includeLines ? inv.Lines.OrderBy(l => l.StoreProduct.Name).ToList() : inv.Lines.ToList();
        return new StoreInventoryResponse
        {
            Id = inv.Id,
            DocumentNo = inv.DocumentNo,
            WarehouseId = inv.WarehouseId,
            WarehouseName = inv.Warehouse?.Name ?? string.Empty,
            CategoryId = inv.CategoryId,
            CategoryName = inv.Category?.Name,
            Status = inv.Status,
            Note = inv.Note,
            CreatedAtUtc = inv.CreatedAtUtc,
            ConfirmedAtUtc = inv.ConfirmedAtUtc,
            ConfirmedByName = inv.ConfirmedByUserId is { } id && names.TryGetValue(id, out var n) ? n : null,
            LineCount = lines.Count,
            CountedCount = lines.Count(l => l.CountedQuantity is not null),
            DifferenceCount = lines.Count(l => Diff(l) != 0),
            SurplusValue = R2(lines.Where(l => Diff(l) > 0).Sum(l => Diff(l) * l.UnitCost)),
            ShortageValue = R2(lines.Where(l => Diff(l) < 0).Sum(l => Diff(l) * l.UnitCost)),
            Lines = includeLines
                ? lines.Select(l => new StoreInventoryLineResponse
                {
                    Id = l.Id,
                    ProductId = l.StoreProductId,
                    ProductName = l.StoreProduct.Name,
                    Barcode = l.StoreProduct.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode).FirstOrDefault(),
                    Unit = l.StoreProduct.Unit,
                    ExpectedQuantity = l.ExpectedQuantity,
                    CountedQuantity = l.CountedQuantity,
                    Difference = Diff(l),
                    UnitCost = l.UnitCost,
                    DifferenceValue = R2(Diff(l) * l.UnitCost),
                    Reason = l.Reason,
                }).ToList()
                : new(),
        };
    }
}
