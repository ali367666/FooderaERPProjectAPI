using Application.StockAssets.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Enums;
using MediatR;

namespace Application.StockAssets.Queries.GetStockAssetHistory;

public class GetStockAssetHistoryQueryHandler : IRequestHandler<GetStockAssetHistoryQuery, List<StockAssetOperationResponse>>
{
    private readonly IStockAssetRepository _assets;
    private readonly IStockWriteOffRepository _writeOffs;
    private readonly ICurrentUserService _currentUser;

    public GetStockAssetHistoryQueryHandler(
        IStockAssetRepository assets, IStockWriteOffRepository writeOffs, ICurrentUserService currentUser)
    {
        _assets = assets;
        _writeOffs = writeOffs;
        _currentUser = currentUser;
    }

    public async Task<List<StockAssetOperationResponse>> Handle(GetStockAssetHistoryQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        var movements = await _assets.GetAssetMovementsAsync(_currentUser.CompanyId, fromUtc, toUtc, query.StockItemId, ct);
        var reasons = await _assets.GetWriteOffReasonsAsync(
            movements.Where(m => m.Type == StockMovementType.WriteOffOut && m.SourceId != null).Select(m => m.SourceId!.Value), ct);
        var names = await _writeOffs.GetUserNamesAsync(movements.Select(m => m.CreatedByUserId).OfType<int>(), ct);

        return movements.Select(m =>
        {
            StockWriteOffReason? reason = m.SourceId is { } id && reasons.TryGetValue(id, out var r) ? r : null;
            var (label, increase) = Describe(m.Type, reason);
            return new StockAssetOperationResponse
            {
                Id = m.Id,
                Date = m.MovementDate,
                StockItemId = m.StockItemId,
                StockItemName = m.StockItem?.Name ?? string.Empty,
                WarehouseId = m.WarehouseId,
                WarehouseName = m.Warehouse?.Name ?? string.Empty,
                Operation = label,
                IsIncrease = increase,
                Quantity = m.Quantity,
                DocumentNo = m.SourceDocumentNo,
                UserName = m.CreatedByUserId is { } uid && names.TryGetValue(uid, out var n) ? n : null,
                Note = m.Note,
            };
        }).ToList();
    }

    /// <summary>The operation's name and whether it grew the stock.</summary>
    internal static (string Label, bool IsIncrease) Describe(StockMovementType type, StockWriteOffReason? reason) => type switch
    {
        StockMovementType.PurchaseIn => ("Alış", true),
        StockMovementType.ManualIn => ("Artım", true),
        StockMovementType.StockEntryIn => ("Anbar mədaxili", true),
        StockMovementType.TransferIn => ("Transfer (daxil)", true),
        StockMovementType.SaleReturnIn => ("Satış qaytarması", true),
        StockMovementType.OrderConsumptionReversalIn => ("Sifariş ləğvi (geri)", true),
        StockMovementType.PurchaseReversalOut => ("Alışın ləğvi", false),
        StockMovementType.PurchaseReturnOut => ("Təchizatçıya qaytarma", false),
        StockMovementType.AdjustmentOut => ("Düzəliş (azalma)", false),
        StockMovementType.TransferOut => ("Transfer (çıxış)", false),
        StockMovementType.OrderConsumptionOut => ("Sifariş sərfi", false),
        StockMovementType.WriteOffOut => (reason switch
        {
            StockWriteOffReason.Broken => "Sınma",
            StockWriteOffReason.Expense => "Xərcə silinmə",
            StockWriteOffReason.Waste => "Tullantı",
            StockWriteOffReason.Spoiled => "Xarab olma",
            StockWriteOffReason.Expired => "Vaxtı keçib",
            StockWriteOffReason.Other => "Digər azalma",
            _ => "Azalma",
        }, false),
        _ => (type.ToString(), false),
    };
}
