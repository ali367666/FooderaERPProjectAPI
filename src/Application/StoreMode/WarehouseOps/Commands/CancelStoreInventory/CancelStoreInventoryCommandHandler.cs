using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.CancelStoreInventory;

public class CancelStoreInventoryCommandHandler : StoreInventoryHandlerBase, IRequestHandler<CancelStoreInventoryCommand, StoreInventoryResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public CancelStoreInventoryCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreInventoryResponse> Handle(CancelStoreInventoryCommand command, CancellationToken ct)
    {
        var inv = await _ops.GetInventoryAsync(command.Id, _currentUser.CompanyId, ct) ?? throw new NotFoundException("İnventarizasiya tapılmadı.");
        await _access.EnsureWarehouseAsync(inv.WarehouseId, ct);
        if (inv.Status != StoreInventoryStatus.Draft)
            throw new BadRequestException("Yalnız açıq inventarizasiyanı ləğv etmək olar.");

        inv.Status = StoreInventoryStatus.Cancelled;
        inv.CancelledAtUtc = DateTime.UtcNow;
        await _ops.SaveChangesAsync(ct);
        return await MapAsync(inv, includeLines: false, ct);
    }
}
