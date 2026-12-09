using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.StockItem.Commands.Patch;

public class PatchStockItemCommandHandler
    : IRequestHandler<PatchStockItemCommand, BaseResponse>
{
    private readonly IStockItemRepository _stockItemRepository;
    private readonly IStockCategoryRepository _stockCategoryRepository;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<PatchStockItemCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public PatchStockItemCommandHandler(
        IStockItemRepository stockItemRepository,
        IStockCategoryRepository stockCategoryRepository,
        IAuditLogService auditLogService,
        ILogger<PatchStockItemCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _stockItemRepository = stockItemRepository;
        _stockCategoryRepository = stockCategoryRepository;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        PatchStockItemCommand request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Patching stock item. Id: {Id}", request.Id);

        var stockItem = await _stockItemRepository.GetByIdAsync(request.Id, cancellationToken);

        if (stockItem is null || !_currentUserService.CanAccessCompany(stockItem.CompanyId))
        {
            _logger.LogWarning("Stock item not found. Id: {Id}", request.Id);
            return BaseResponse.Fail("Stok məhsulu tapılmadı.");
        }

        if (request.Request.CategoryId.HasValue)
        {
            var categoryExists = await _stockCategoryRepository.ExistsInCompanyAsync(
                request.Request.CategoryId.Value,
                stockItem.CompanyId,
                cancellationToken);

            if (!categoryExists)
            {
                _logger.LogWarning(
                    "Stock category not found. CategoryId: {CategoryId}",
                    request.Request.CategoryId.Value);

                return BaseResponse.Fail("Stok kateqoriyası tapılmadı.");
            }
        }

        // A changed barcode must not collide with another product of the company (creating checks it too).
        if (!string.IsNullOrWhiteSpace(request.Request.Barcode)
            && request.Request.Barcode != stockItem.Barcode
            && await _stockItemRepository.BarcodeExistsAsync(request.Request.Barcode, stockItem.CompanyId, cancellationToken))
        {
            return BaseResponse.Fail("Bu barkod şirkətdə artıq mövcuddur.");
        }

        var oldName = stockItem.Name;
        var oldBarcode = stockItem.Barcode;
        var oldType = stockItem.Type;
        var oldUnit = stockItem.Unit;
        var oldCategoryId = stockItem.CategoryId;

        if (!string.IsNullOrWhiteSpace(request.Request.Name))
            stockItem.Name = request.Request.Name.Trim();

        if (request.Request.Barcode is not null)
            stockItem.Barcode = request.Request.Barcode;

        if (request.Request.Type.HasValue)
            stockItem.Type = request.Request.Type.Value;

        if (request.Request.Unit.HasValue)
            stockItem.Unit = request.Request.Unit.Value;

        if (request.Request.CategoryId.HasValue)
            stockItem.CategoryId = request.Request.CategoryId.Value;

        if (request.Request.SalePrice.HasValue)
            stockItem.SalePrice = request.Request.SalePrice.Value;

        stockItem.IsActive = request.Request.IsActive ?? stockItem.IsActive;
        stockItem.Description = OptionalFields.Text(request.Request.Description, stockItem.Description, 500, "Təsvir");
        stockItem.MinimumStock = OptionalFields.MinimumStock(request.Request.MinimumStock, stockItem.MinimumStock);

        _stockItemRepository.Update(stockItem);
        await _stockItemRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "StockItem",
                    EntityId = stockItem.Id.ToString(),
                    ActionType = "Patch",
                    Message = $"Stok məhsulu yeniləndi. Id: {stockItem.Id}, Köhnə ad: {oldName}, Yeni ad: {stockItem.Name}, Köhnə barkod: {oldBarcode}, Yeni barkod: {stockItem.Barcode}, Köhnə növ: {AzerbaijaniNames.Value(oldType)}, Yeni növ: {AzerbaijaniNames.Value(stockItem.Type)}, Köhnə ölçü vahidi: {AzerbaijaniNames.Value(oldUnit)}, Yeni ölçü vahidi: {AzerbaijaniNames.Value(stockItem.Unit)}, Köhnə kateqoriya: {oldCategoryId}, Yeni kateqoriya: {stockItem.CategoryId}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "StockItem üçün audit log yazıldı. StockItemId: {StockItemId}",
                stockItem.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "StockItem patch audit log yazılarkən xəta baş verdi. StockItemId: {StockItemId}",
                stockItem.Id);
        }

        _logger.LogInformation("Stock item patched successfully. Id: {Id}", stockItem.Id);

        return BaseResponse.Ok("Stok məhsulu yeniləndi.");
    }
}