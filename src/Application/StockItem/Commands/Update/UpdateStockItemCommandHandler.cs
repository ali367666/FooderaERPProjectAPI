using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.StockItem.Commands.Update;

public class UpdateStockItemCommandHandler
    : IRequestHandler<UpdateStockItemCommand, BaseResponse>
{
    private readonly IStockItemRepository _stockItemRepository;
    private readonly IStockCategoryRepository _stockCategoryRepository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<UpdateStockItemCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public UpdateStockItemCommandHandler(
        IStockItemRepository stockItemRepository,
        IStockCategoryRepository stockCategoryRepository,
        IRestaurantRepository restaurantRepository,
        IAuditLogService auditLogService,
        ILogger<UpdateStockItemCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _stockItemRepository = stockItemRepository;
        _stockCategoryRepository = stockCategoryRepository;
        _restaurantRepository = restaurantRepository;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        UpdateStockItemCommand request,
        CancellationToken cancellationToken)
    {
        request.Request.CompanyId = _currentUserService.ResolveCompanyId(request.Request.CompanyId);
        _logger.LogInformation("Updating stock item. Id: {Id}", request.Id);

        var stockItem = await _stockItemRepository.GetByIdAsync(request.Id, cancellationToken);

        if (stockItem is null || !_currentUserService.CanAccessCompany(stockItem.CompanyId))
        {
            _logger.LogWarning("Stock item not found. Id: {Id}", request.Id);
            return BaseResponse.Fail("Stok məhsulu tapılmadı.");
        }

        var categoryExists = await _stockCategoryRepository.ExistsInCompanyAsync(
            request.Request.CategoryId,
            request.Request.CompanyId,
            cancellationToken);

        if (!categoryExists)
        {
            _logger.LogWarning(
                "Stock category not found. CategoryId: {CategoryId}",
                request.Request.CategoryId);

            return BaseResponse.Fail("Stok kateqoriyası tapılmadı.");
        }

        if (request.Request.RestaurantId.HasValue)
        {
            var restaurant = await _restaurantRepository.GetByIdAsync(
                request.Request.RestaurantId.Value,
                cancellationToken);

            if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            {
                _logger.LogWarning(
                    "Restaurant not found. RestaurantId: {RestaurantId}",
                    request.Request.RestaurantId.Value);

                return BaseResponse.Fail("Filial tapılmadı.");
            }
        }

        // A changed barcode must not collide with another product of the company (creating checks it too).
        if (!string.IsNullOrWhiteSpace(request.Request.Barcode)
            && request.Request.Barcode != stockItem.Barcode
            && await _stockItemRepository.BarcodeExistsAsync(request.Request.Barcode, request.Request.CompanyId, cancellationToken))
        {
            return BaseResponse.Fail("Bu barkod şirkətdə artıq mövcuddur.");
        }

        var oldName = stockItem.Name;
        var oldBarcode = stockItem.Barcode;
        var oldType = stockItem.Type;
        var oldUnit = stockItem.Unit;
        var oldCategoryId = stockItem.CategoryId;
        var oldCompanyId = stockItem.CompanyId;
        

        stockItem.Name = request.Request.Name;
        stockItem.Barcode = request.Request.Barcode;
        stockItem.Type = request.Request.Type;
        stockItem.Unit = request.Request.Unit;
        stockItem.CategoryId = request.Request.CategoryId;
        stockItem.CompanyId = request.Request.CompanyId;
        stockItem.SalePrice = request.Request.SalePrice;
        // stockItem.RestaurantId = request.Request.RestaurantId;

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
                    ActionType = "Update",
                    Message = $"Stok məhsulu yeniləndi. Id: {stockItem.Id}, Köhnə ad: {oldName}, Yeni ad: {stockItem.Name}, Köhnə barkod: {oldBarcode}, Yeni barkod: {stockItem.Barcode}, Köhnə növ: {AzerbaijaniNames.Value(oldType)}, Yeni növ: {AzerbaijaniNames.Value(stockItem.Type)}, Köhnə ölçü vahidi: {AzerbaijaniNames.Value(oldUnit)}, Yeni ölçü vahidi: {AzerbaijaniNames.Value(stockItem.Unit)}, Köhnə kateqoriya: {oldCategoryId}, Yeni kateqoriya: {stockItem.CategoryId}, Köhnə şirkət: {oldCompanyId}, Yeni şirkət: {stockItem.CompanyId}",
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
                "StockItem update audit log yazılarkən xəta baş verdi. StockItemId: {StockItemId}",
                stockItem.Id);
        }

        _logger.LogInformation("Stock item updated successfully. Id: {Id}", stockItem.Id);

        return BaseResponse.Ok("Stok məhsulu yeniləndi.");
    }
}