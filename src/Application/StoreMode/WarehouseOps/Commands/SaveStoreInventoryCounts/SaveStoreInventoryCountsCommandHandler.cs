using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.SaveStoreInventoryCounts;

public class SaveStoreInventoryCountsCommandHandler : StoreInventoryHandlerBase, IRequestHandler<SaveStoreInventoryCountsCommand, StoreInventoryResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public SaveStoreInventoryCountsCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreInventoryResponse> Handle(SaveStoreInventoryCountsCommand command, CancellationToken ct)
    {
        var inv = await _ops.GetInventoryAsync(command.Id, _currentUser.CompanyId, ct) ?? throw new NotFoundException("İnventarizasiya tapılmadı.");
        await _access.EnsureWarehouseAsync(inv.WarehouseId, ct);
        if (inv.Status != StoreInventoryStatus.Draft)
            throw new BadRequestException("Bağlanmış inventarizasiyada say dəyişmək olmaz.");

        foreach (var c in command.Request.Lines ?? new())
        {
            var line = inv.Lines.FirstOrDefault(l => l.Id == c.LineId)
                ?? throw new BadRequestException("Sətir bu inventarizasiyaya aid deyil.");
            if (c.CountedQuantity is < 0)
                throw new BadRequestException($"\"{line.StoreProduct.Name}\" üçün sayılan miqdar mənfi ola bilməz.");
            if (c.CountedQuantity is { } q && line.StoreProduct.Unit == UnitOfMeasure.Piece && q != Math.Floor(q))
                throw new BadRequestException($"\"{line.StoreProduct.Name}\" ədədlə sayılır, miqdar tam olmalıdır.");

            line.CountedQuantity = c.CountedQuantity;
            line.Reason = string.IsNullOrWhiteSpace(c.Reason) ? null : c.Reason.Trim();
        }

        await _ops.SaveChangesAsync(ct);
        return await MapAsync(inv, includeLines: true, ct);
    }
}
