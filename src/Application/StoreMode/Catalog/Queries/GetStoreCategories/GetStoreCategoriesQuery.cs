using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.GetStoreCategories;

// ---- Categories ----------------------------------------------------------------------------

public record GetStoreCategoriesQuery : IRequest<List<StoreCategoryResponse>>;
