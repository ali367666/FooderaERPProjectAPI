using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Notifications;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.ReceiveStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.SaveStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.ShipStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.SubmitStoreTransfer;
using Application.StoreMode.WarehouseOps.Queries.GetStoreTransfer;
using Application.StoreMode.WarehouseOps.Queries.GetStoreTransfers;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StoreTransfersHandlers
{
    private readonly GetStoreTransfersQueryHandler _getStoreTransfersQuery;
    private readonly GetStoreTransferQueryHandler _getStoreTransferQuery;
    private readonly SaveStoreTransferCommandHandler _saveStoreTransferCommand;
    private readonly SubmitStoreTransferCommandHandler _submitStoreTransferCommand;
    private readonly CancelStoreTransferCommandHandler _cancelStoreTransferCommand;
    private readonly ShipStoreTransferCommandHandler _shipStoreTransferCommand;
    private readonly ReceiveStoreTransferCommandHandler _receiveStoreTransferCommand;

    public StoreTransfersHandlers(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, StoreNotifier notifier, Application.StoreMode.Access.StoreAccessService access)
    {
        _getStoreTransfersQuery = new GetStoreTransfersQueryHandler(ops, store, currentUser, access);
        _getStoreTransferQuery = new GetStoreTransferQueryHandler(ops, store, currentUser, access);
        _saveStoreTransferCommand = new SaveStoreTransferCommandHandler(ops, store, currentUser, access);
        _submitStoreTransferCommand = new SubmitStoreTransferCommandHandler(ops, store, currentUser, access);
        _cancelStoreTransferCommand = new CancelStoreTransferCommandHandler(ops, store, currentUser, access);
        _shipStoreTransferCommand = new ShipStoreTransferCommandHandler(ops, store, currentUser, unitOfWork, notifier, access);
        _receiveStoreTransferCommand = new ReceiveStoreTransferCommandHandler(ops, store, currentUser, unitOfWork, notifier, access);
    }

    public Task<List<StoreTransferResponse>> Handle(GetStoreTransfersQuery request, CancellationToken ct = default)
        => _getStoreTransfersQuery.Handle(request, ct);

    public Task<StoreTransferResponse> Handle(GetStoreTransferQuery request, CancellationToken ct = default)
        => _getStoreTransferQuery.Handle(request, ct);

    public Task<StoreTransferResponse> Handle(SaveStoreTransferCommand request, CancellationToken ct = default)
        => _saveStoreTransferCommand.Handle(request, ct);

    public Task<StoreTransferResponse> Handle(SubmitStoreTransferCommand request, CancellationToken ct = default)
        => _submitStoreTransferCommand.Handle(request, ct);

    public Task<StoreTransferResponse> Handle(CancelStoreTransferCommand request, CancellationToken ct = default)
        => _cancelStoreTransferCommand.Handle(request, ct);

    public Task<StoreTransferResponse> Handle(ShipStoreTransferCommand request, CancellationToken ct = default)
        => _shipStoreTransferCommand.Handle(request, ct);

    public Task<StoreTransferResponse> Handle(ReceiveStoreTransferCommand request, CancellationToken ct = default)
        => _receiveStoreTransferCommand.Handle(request, ct);
}
