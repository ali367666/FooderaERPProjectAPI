using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade;
using Application.StoreMode.Trade.Commands.CancelStorePurchase;
using Application.StoreMode.Trade.Commands.ConfirmStorePurchase;
using Application.StoreMode.Trade.Commands.ReturnStorePurchase;
using Application.StoreMode.Trade.Commands.SaveStorePurchase;
using Application.StoreMode.Trade.Queries.GetStorePurchase;
using Application.StoreMode.Trade.Queries.SearchStorePurchases;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StorePurchasesHandlers
{
    private readonly SaveStorePurchaseCommandHandler _saveStorePurchaseCommand;
    private readonly GetStorePurchaseQueryHandler _getStorePurchaseQuery;
    private readonly SearchStorePurchasesQueryHandler _searchStorePurchasesQuery;
    private readonly ConfirmStorePurchaseCommandHandler _confirmStorePurchaseCommand;
    private readonly CancelStorePurchaseCommandHandler _cancelStorePurchaseCommand;
    private readonly ReturnStorePurchaseCommandHandler _returnStorePurchaseCommand;

    public StorePurchasesHandlers(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StorePaymentService payments, Application.StoreMode.Access.StoreAccessService access)
    {
        _saveStorePurchaseCommand = new SaveStorePurchaseCommandHandler(trade, store, currentUser, access);
        _getStorePurchaseQuery = new GetStorePurchaseQueryHandler(trade, store, currentUser, access);
        _searchStorePurchasesQuery = new SearchStorePurchasesQueryHandler(trade, store, currentUser, access);
        _confirmStorePurchaseCommand = new ConfirmStorePurchaseCommandHandler(trade, store, currentUser, unitOfWork, payments, access);
        _cancelStorePurchaseCommand = new CancelStorePurchaseCommandHandler(trade, store, currentUser, unitOfWork, access);
        _returnStorePurchaseCommand = new ReturnStorePurchaseCommandHandler(trade, store, currentUser, unitOfWork, access);
    }

    public Task<StorePurchaseResponse> Handle(SaveStorePurchaseCommand request, CancellationToken ct = default)
        => _saveStorePurchaseCommand.Handle(request, ct);

    public Task<StorePurchaseResponse> Handle(GetStorePurchaseQuery request, CancellationToken ct = default)
        => _getStorePurchaseQuery.Handle(request, ct);

    public Task<StorePurchasePageResponse> Handle(SearchStorePurchasesQuery request, CancellationToken ct = default)
        => _searchStorePurchasesQuery.Handle(request, ct);

    public Task<StorePurchaseResponse> Handle(ConfirmStorePurchaseCommand request, CancellationToken ct = default)
        => _confirmStorePurchaseCommand.Handle(request, ct);

    public Task<StorePurchaseResponse> Handle(CancelStorePurchaseCommand request, CancellationToken ct = default)
        => _cancelStorePurchaseCommand.Handle(request, ct);

    public Task<StorePurchaseResponse> Handle(ReturnStorePurchaseCommand request, CancellationToken ct = default)
        => _returnStorePurchaseCommand.Handle(request, ct);
}
