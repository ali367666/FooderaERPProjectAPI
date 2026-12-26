using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.SearchStoreProducts;

// ---- Products ------------------------------------------------------------------------------

public record SearchStoreProductsQuery(string? Term, int? CategoryId, bool? IsActive, int Page, int PageSize, int? WarehouseId, bool NewestFirst = false)
    : IRequest<StoreProductPageResponse>;
