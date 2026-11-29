using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using MediatR;

namespace Application.StockAssets.Commands.CreateStockAssetIncrease;

public class CreateStockAssetIncreaseCommandHandler : IRequestHandler<CreateStockAssetIncreaseCommand, BaseResponse>
{
    private readonly IStockPurchaseRepository _purchases;
    private readonly IWarehouseStockRepository _warehouseStocks;
    private readonly IStockMovementRepository _movements;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public CreateStockAssetIncreaseCommandHandler(
        IStockPurchaseRepository purchases, IWarehouseStockRepository warehouseStocks, IStockMovementRepository movements, ICurrentUserService currentUser, IUnitOfWork unitOfWork)
    {
        _purchases = purchases;
        _warehouseStocks = warehouseStocks;
        _movements = movements;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<BaseResponse> Handle(CreateStockAssetIncreaseCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var now = DateTime.UtcNow;

        if (request.Quantity <= 0)
            return Fail("Artım miqdarı 0-dan böyük olmalıdır.");
        if (!await _purchases.WarehouseExistsAsync(companyId, request.WarehouseId, ct))
            return Fail("Anbar tapılmadı.");

        var item = (await _purchases.GetStockItemsAsync(companyId, new[] { request.StockItemId }, ct)).FirstOrDefault();
        if (item is null)
            return Fail("Stok məhsulu tapılmadı.");

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var stock = await _warehouseStocks.GetOrCreateZeroBalanceAsync(
                companyId, request.WarehouseId, request.StockItemId, (int)item.Unit, userId, now, ct);
            stock.Quantity += request.Quantity;
            stock.LastModifiedAtUtc = now;
            stock.LastModifiedByUserId = userId;

            await _movements.AddAsync(new StockMovement
            {
                CompanyId = companyId,
                WarehouseId = request.WarehouseId,
                FromWarehouseId = null,
                ToWarehouseId = request.WarehouseId,
                StockItemId = request.StockItemId,
                Type = StockMovementType.ManualIn,
                SourceType = StockMovementSourceType.StockAdjustment,
                MovementDate = now,
                Quantity = request.Quantity,
                Note = string.IsNullOrWhiteSpace(request.Note) ? "Əl ilə artım" : request.Note.Trim(),
                CreatedByUserId = userId,
                CreatedAtUtc = now,
            }, ct);

            await _movements.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        return new BaseResponse { Success = true, Message = "Stok artırıldı." };
    }

    private static BaseResponse Fail(string message) => new() { Success = false, Message = message };
}
