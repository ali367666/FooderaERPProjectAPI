using Application.StockMovements.Dtos.Response;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;

namespace Application.StockMovements;

/// <summary>A stock movement as a list row; the plain list and the paged list show the same thing.</summary>
public static class StockMovementListItemMapper
{
    public static StockMovementListItemResponse ToResponse(StockMovement x) => new()
    {
        CompanyId = x.CompanyId,
        Id = x.Id,
        SourceDocumentNo = x.SourceDocumentNo,
        StockItemId = x.StockItemId,
        StockItemName = x.StockItem.Name,
        StockItemUnit = x.StockItem.Unit,
        WarehouseName = x.Warehouse.Name,
        FromWarehouseName = x.FromWarehouse?.Name,
        ToWarehouseName = x.ToWarehouse?.Name,
        Quantity = x.Quantity,
        MovementType = MovementTypeLabel(x.Type),
        SourceType = SourceTypeLabel(x.SourceType),
        MovementDate = x.MovementDate,
        Note = x.Note
    };

    private static string MovementTypeLabel(StockMovementType t) => t switch
    {
        StockMovementType.TransferOut => "Transfer out",
        StockMovementType.TransferIn => "Transfer in",
        StockMovementType.StockEntryIn => "Stock entry (in)",
        StockMovementType.PurchaseIn => "Purchase (in)",
        StockMovementType.PurchaseReversalOut => "Purchase cancelled (out)",
        _ => t.ToString()
    };

    private static string SourceTypeLabel(StockMovementSourceType t) => t switch
    {
        StockMovementSourceType.WarehouseTransfer => "Warehouse transfer",
        StockMovementSourceType.StockEntryDocument => "Stock entry document",
        StockMovementSourceType.StockPurchase => "Stock purchase",
        _ => t.ToString()
    };
}
