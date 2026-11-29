using MediatR;

namespace Application.StoreMode.Catalog.Queries.ExportStoreProducts;

/// <summary>All products as CSV (UTF-8, ";" separated, so Excel opens it directly).</summary>
public record ExportStoreProductsQuery : IRequest<string>;
