using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using MediatR;

namespace Application.StoreMode.WarehouseOps.Commands.StartStoreInventory;

public class StartStoreInventoryCommandHandler : StoreInventoryHandlerBase, IRequestHandler<StartStoreInventoryCommand, StoreInventoryResponse>
{
    private readonly IStoreWarehouseOpsRepository _ops;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public StartStoreInventoryCommandHandler(
        IStoreWarehouseOpsRepository ops, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(store)
    {
        _ops = ops;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreInventoryResponse> Handle(StartStoreInventoryCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        await _access.EnsureWarehouseAsync(dto.WarehouseId, ct);
        if (!await _store.WarehouseExistsAsync(companyId, dto.WarehouseId, ct))
            throw new BadRequestException("Anbar tapılmadı.");
        if (dto.CategoryId is { } categoryId && await _store.GetCategoryAsync(categoryId, companyId, ct) is null)
            throw new BadRequestException("Kateqoriya tapılmadı.");
        if (await _ops.OpenInventoryExistsAsync(companyId, dto.WarehouseId, dto.CategoryId, ct))
            throw new BadRequestException("Bu anbar üçün açıq inventarizasiya var; əvvəlcə onu təsdiqləyin və ya ləğv edin.");

        var products = await _ops.GetCountableProductsAsync(companyId, dto.WarehouseId, dto.CategoryId, ct);
        if (products.Count == 0)
            throw new BadRequestException("Sayılacaq məhsul tapılmadı (bu anbarda qalığı olan məhsul yoxdur).");

        var inv = new StoreInventory
        {
            CompanyId = companyId,
            DocumentNo = Guid.NewGuid().ToString("N"),
            WarehouseId = dto.WarehouseId,
            CategoryId = dto.CategoryId,
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim(),
            CreatedByUserId = _currentUser.UserId,
            // What the system expects is frozen now; selling during the count does not change it.
            Lines = products.Select(p => new StoreInventoryLine
            {
                StoreProductId = p.Product.Id,
                ExpectedQuantity = p.Quantity,
                UnitCost = p.Product.AverageCost,
            }).ToList(),
        };
        await _ops.AddInventoryAsync(inv, ct);
        await _ops.SaveChangesAsync(ct);
        inv.DocumentNo = $"INV-{inv.Id:D6}";
        await _ops.SaveChangesAsync(ct);

        var saved = await _ops.GetInventoryAsync(inv.Id, companyId, ct) ?? inv;
        return await MapAsync(saved, includeLines: true, ct);
    }
}
