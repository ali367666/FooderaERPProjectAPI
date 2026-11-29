using Application.StockItem.Dtos.Responce;
using MediatR;

namespace Application.StockItem.Queries.LookupStockItemBarcode;

/// <summary>A scanned barcode: what the system already knows about the product, to fill the new item's form.</summary>
public record LookupStockItemBarcodeQuery(string Barcode, int? CompanyId = null) : IRequest<BarcodeLookupResponse>;
