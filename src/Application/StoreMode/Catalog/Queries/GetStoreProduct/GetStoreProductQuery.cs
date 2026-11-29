using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.GetStoreProduct;

public record GetStoreProductQuery(int Id, int? WarehouseId = null) : IRequest<StoreProductResponse>;
