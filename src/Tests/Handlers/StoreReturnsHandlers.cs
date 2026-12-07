using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Returns;
using Application.StoreMode.Returns.Commands.CreateStoreExchange;
using Application.StoreMode.Returns.Commands.CreateStoreReturn;
using Application.StoreMode.Returns.Queries.FindStoreSaleForReturn;
using Application.StoreMode.Returns.Queries.GetStoreReturn;
using Application.StoreMode.Returns.Queries.SearchStoreReturns;
using Application.StoreMode.Sales;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StoreReturnsHandlers
{
    private readonly FindStoreSaleForReturnQueryHandler _findStoreSaleForReturnQuery;
    private readonly CreateStoreReturnCommandHandler _createStoreReturnCommand;
    private readonly CreateStoreExchangeCommandHandler _createStoreExchangeCommand;
    private readonly GetStoreReturnQueryHandler _getStoreReturnQuery;
    private readonly SearchStoreReturnsQueryHandler _searchStoreReturnsQuery;

    public StoreReturnsHandlers(
        IStoreRepository repository, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreReturnProcessor returns, StoreSaleProcessor sales, Application.StoreMode.Access.StoreAccessService access)
    {
        _findStoreSaleForReturnQuery = new FindStoreSaleForReturnQueryHandler(repository, currentUser, sales, access);
        _createStoreReturnCommand = new CreateStoreReturnCommandHandler(repository, currentUser, unitOfWork, returns);
        _createStoreExchangeCommand = new CreateStoreExchangeCommandHandler(repository, currentUser, unitOfWork, returns, sales);
        _getStoreReturnQuery = new GetStoreReturnQueryHandler(repository, currentUser, returns);
        _searchStoreReturnsQuery = new SearchStoreReturnsQueryHandler(repository, currentUser, returns, access);
    }

    public Task<StoreSaleForReturnResponse> Handle(FindStoreSaleForReturnQuery request, CancellationToken ct = default)
        => _findStoreSaleForReturnQuery.Handle(request, ct);

    public Task<StoreReturnResponse> Handle(CreateStoreReturnCommand request, CancellationToken ct = default)
        => _createStoreReturnCommand.Handle(request, ct);

    public Task<StoreExchangeResponse> Handle(CreateStoreExchangeCommand request, CancellationToken ct = default)
        => _createStoreExchangeCommand.Handle(request, ct);

    public Task<StoreReturnResponse> Handle(GetStoreReturnQuery request, CancellationToken ct = default)
        => _getStoreReturnQuery.Handle(request, ct);

    public Task<List<StoreReturnResponse>> Handle(SearchStoreReturnsQuery request, CancellationToken ct = default)
        => _searchStoreReturnsQuery.Handle(request, ct);
}
