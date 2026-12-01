using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.FindStoreProductByCode;

/// <summary>The POS scan: one active product by barcode or SKU, with the stock of the till's warehouse.</summary>
public record FindStoreProductByCodeQuery(string Code, int? WarehouseId) : IRequest<StoreProductResponse>;
