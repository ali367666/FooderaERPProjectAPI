using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.SubmitStoreTransfer;

public class SubmitStoreTransferCommandHandler : StoreTransfersHandlerBase, IRequestHandler<SubmitStoreTransferCommand, StoreTransferResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public SubmitStoreTransferCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreTransferResponse> Handle(SubmitStoreTransferCommand command, CancellationToken ct)
    {
        var transfer = await _ops.GetTransferAsync(command.Id, _currentUser.CompanyId, ct) ?? throw new NotFoundException("Transfer tapılmadı.");
        await _access.EnsureAnyWarehouseAsync(ct, transfer.FromWarehouseId, transfer.ToWarehouseId);
        if (transfer.Status != StoreTransferStatus.Draft)
            throw new BadRequestException("Yalnız qaralama transferi göndərişə təqdim etmək olar.");
        if (transfer.Lines.Count == 0)
            throw new BadRequestException("Transferin sətri yoxdur.");

        transfer.Status = StoreTransferStatus.Pending;
        await _ops.SaveChangesAsync(ct);
        return await MapAsync(transfer, true, ct);
    }
}
