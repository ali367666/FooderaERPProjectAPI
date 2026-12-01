using Application.StoreMode.Catalog.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Catalog.Commands.ImportStoreProducts;

/// <summary>Creates or updates products from CSV; a row is matched by SKU, then barcode. Bad rows are reported and skipped.</summary>
public record ImportStoreProductsCommand(string Csv) : IRequest<StoreProductImportResult>;
