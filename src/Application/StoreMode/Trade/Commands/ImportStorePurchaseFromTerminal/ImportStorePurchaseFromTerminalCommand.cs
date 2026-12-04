using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ImportStorePurchaseFromTerminal;

/// <summary>
/// Turns the file a data-collection terminal unloads (one row per scan: barcode or code; quantity; optional purchase price) into a
/// draft purchase. Nothing reaches the stock until the draft is confirmed.
/// </summary>
public record ImportStorePurchaseFromTerminalCommand(int SupplierId, int WarehouseId, string? SupplierInvoiceNo, string Text)
    : IRequest<StorePurchaseTerminalImportResponse>;
