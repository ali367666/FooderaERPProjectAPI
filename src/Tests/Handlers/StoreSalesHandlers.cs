using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Approvals;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Notifications;
using Application.StoreMode.Sales;
using Application.StoreMode.Sales.Commands.CancelStoreSale;
using Application.StoreMode.Sales.Commands.CreateStoreSale;
using Application.StoreMode.Sales.Queries.GetStoreSale;
using Application.StoreMode.Sales.Queries.SearchStoreSales;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StoreSalesHandlers
{
    private readonly CreateStoreSaleCommandHandler _createStoreSaleCommand;
    private readonly CancelStoreSaleCommandHandler _cancelStoreSaleCommand;
    private readonly GetStoreSaleQueryHandler _getStoreSaleQuery;
    private readonly SearchStoreSalesQueryHandler _searchStoreSalesQuery;

    public StoreSalesHandlers(
        Application.StoreMode.Access.StoreAccessService access, IStoreRepository repository, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreSaleProcessor processor, StoreApprovalService approvals, IStoreCustomerRepository customers, IStoreTradeRepository trade, StoreNotifier notifier, ICompanySettingsRepository companySettings)
    {
        _createStoreSaleCommand = new CreateStoreSaleCommandHandler(repository, currentUser, unitOfWork, processor, notifier);
        _cancelStoreSaleCommand = new CancelStoreSaleCommandHandler(repository, currentUser, processor, approvals, customers, trade, companySettings);
        _getStoreSaleQuery = new GetStoreSaleQueryHandler(access, repository, currentUser, processor);
        _searchStoreSalesQuery = new SearchStoreSalesQueryHandler(access, repository, currentUser);
    }

    public Task<StoreSaleResponse> Handle(CreateStoreSaleCommand request, CancellationToken ct = default)
        => _createStoreSaleCommand.Handle(request, ct);

    public Task<StoreSaleResponse> Handle(CancelStoreSaleCommand request, CancellationToken ct = default)
        => _cancelStoreSaleCommand.Handle(request, ct);

    public Task<StoreSaleResponse> Handle(GetStoreSaleQuery request, CancellationToken ct = default)
        => _getStoreSaleQuery.Handle(request, ct);

    public Task<StoreSalePageResponse> Handle(SearchStoreSalesQuery request, CancellationToken ct = default)
        => _searchStoreSalesQuery.Handle(request, ct);
}
