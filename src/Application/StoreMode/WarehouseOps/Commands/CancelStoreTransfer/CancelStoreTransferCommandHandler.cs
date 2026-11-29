using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.CancelStoreTransfer;

public class CancelStoreTransferCommandHandler : StoreTransfersHandlerBase, IRequestHandler<CancelStoreTransferCommand, StoreTransferResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public CancelStoreTransferCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreTransferResponse> Handle(CancelStoreTransferCommand command, CancellationToken ct)
    {
        var transfer = await _ops.GetTransferAsync(command.Id, _currentUser.CompanyId, ct) ?? throw new NotFoundException("Transfer tapılmadı.");
        await _access.EnsureAnyWarehouseAsync(ct, transfer.FromWarehouseId, transfer.ToWarehouseId);
        if (transfer.Status is not (StoreTransferStatus.Draft or StoreTransferStatus.Pending))
            throw new BadRequestException("Göndərilmiş transferi ləğv etmək olmaz; qəbul edin və ya çatışmazlıqla bağlayın.");

        transfer.Status = StoreTransferStatus.Cancelled;
        transfer.CancelledAtUtc = DateTime.UtcNow;
        await _ops.SaveChangesAsync(ct);
        return await MapAsync(transfer, true, ct);
    }
}
