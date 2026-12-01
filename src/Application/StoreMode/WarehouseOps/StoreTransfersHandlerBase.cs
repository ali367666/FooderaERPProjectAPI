using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;

namespace Application.StoreMode.WarehouseOps;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreTransfersHandlerBase
{
    protected readonly IStoreRepository _store;

    protected StoreTransfersHandlerBase(IStoreRepository store)
    {
        _store = store;
    }

    protected static readonly char[] Sep = { ',' };

    protected static List<string> Split(string? s)
        => (s ?? string.Empty).Split(Sep, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    protected async Task<StoreTransferResponse> MapAsync(StoreTransfer t, bool includeLines, CancellationToken ct)
    {
        var names = await _store.GetUserNamesAsync(
            new[] { t.CreatedByUserId, t.ShippedByUserId, t.ReceivedByUserId }.OfType<int>(), ct);
        string? Name(int? id) => id is { } v && names.TryGetValue(v, out var n) ? n : null;

        var open = t.Status is StoreTransferStatus.Shipped or StoreTransferStatus.PartiallyReceived;
        decimal InTransit(StoreTransferLine l) => open ? Math.Max(0, l.ShippedQuantity - l.ReceivedQuantity) : 0m;

        return new StoreTransferResponse
        {
            Id = t.Id,
            DocumentNo = t.DocumentNo,
            FromWarehouseId = t.FromWarehouseId,
            FromWarehouseName = t.FromWarehouse?.Name ?? string.Empty,
            ToWarehouseId = t.ToWarehouseId,
            ToWarehouseName = t.ToWarehouse?.Name ?? string.Empty,
            Status = t.Status,
            Note = t.Note,
            CreatedAtUtc = t.CreatedAtUtc,
            CreatedByName = Name(t.CreatedByUserId),
            ShippedAtUtc = t.ShippedAtUtc,
            ShippedByName = Name(t.ShippedByUserId),
            ReceivedAtUtc = t.ReceivedAtUtc,
            ReceivedByName = Name(t.ReceivedByUserId),
            LineCount = t.Lines.Count,
            InTransitValue = Math.Round(t.Lines.Sum(l => InTransit(l) * l.UnitCost), 2, MidpointRounding.AwayFromZero),
            Lines = includeLines
                ? t.Lines.OrderBy(l => l.Id).Select(l => new StoreTransferLineResponse
                {
                    Id = l.Id,
                    ProductId = l.StoreProductId,
                    ProductName = l.StoreProduct?.Name ?? string.Empty,
                    TracksSerial = l.StoreProduct?.TracksSerial ?? false,
                    Quantity = l.Quantity,
                    ShippedQuantity = l.ShippedQuantity,
                    ReceivedQuantity = l.ReceivedQuantity,
                    ShortageQuantity = l.ShortageQuantity,
                    InTransitQuantity = InTransit(l),
                    SerialNumbers = Split(l.SerialNumbers),
                    ReceivedSerialNumbers = Split(l.ReceivedSerialNumbers),
                }).ToList()
                : new(),
        };
    }
}
