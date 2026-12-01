using MediatR;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Catalog.Commands.ImportStoreProducts;
using Application.StoreMode.Catalog.Dtos.Response;
using Application.StoreMode.Catalog.Queries.ExportStoreProducts;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StoreProductCsvHandlers
{
    public const string Header = ExportStoreProductsQueryHandler.Header;

    private readonly ExportStoreProductsQueryHandler _exportStoreProductsQuery;
    private readonly ImportStoreProductsCommandHandler _importStoreProductsCommand;

    public StoreProductCsvHandlers(
        IStoreRepository repository, ICurrentUserService currentUser, IMediator mediator)
    {
        _exportStoreProductsQuery = new ExportStoreProductsQueryHandler(repository, currentUser);
        _importStoreProductsCommand = new ImportStoreProductsCommandHandler(repository, currentUser, mediator);
    }

    public Task<string> Handle(ExportStoreProductsQuery request, CancellationToken ct = default)
        => _exportStoreProductsQuery.Handle(request, ct);

    public Task<StoreProductImportResult> Handle(ImportStoreProductsCommand request, CancellationToken ct = default)
        => _importStoreProductsCommand.Handle(request, ct);
}
