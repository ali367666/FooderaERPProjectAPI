using Application.Common.Interfaces;
using System.Text.Json;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.StockCategory.Commands.Delete;

public class DeleteStockCategoryCommandHandler
    : IRequestHandler<DeleteStockCategoryCommand, BaseResponse>
{
    private readonly IStockCategoryRepository _stockCategoryRepository;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<DeleteStockCategoryCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public DeleteStockCategoryCommandHandler(
        IStockCategoryRepository stockCategoryRepository,
        IAuditLogService auditLogService,
        ILogger<DeleteStockCategoryCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _stockCategoryRepository = stockCategoryRepository;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        DeleteStockCategoryCommand request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "DeleteStockCategoryCommand started. Id: {Id}",
            request.Id);

        var category = await _stockCategoryRepository.GetByIdAsync(
            request.Id,
            cancellationToken);

        if (category is null || !_currentUserService.CanAccessCompany(category.CompanyId))
        {
            _logger.LogWarning(
                "DeleteStockCategory failed. Category not found. Id: {Id}",
                request.Id);

            return BaseResponse.Fail("Stok kateqoriyası tapılmadı.");
        }

        var hasChildren = await _stockCategoryRepository.HasChildrenAsync(
            request.Id,
            cancellationToken);

        if (hasChildren)
        {
            _logger.LogWarning(
                "DeleteStockCategory failed. Category has children. Id: {Id}",
                request.Id);

            return BaseResponse.Fail("Alt kateqoriyaları olan kateqoriyanı silmək olmaz.");
        }

        var itemCounts = await _stockCategoryRepository.GetItemCountsAsync(new[] { category.Id }, cancellationToken);
        if (itemCounts.GetValueOrDefault(category.Id) > 0)
        {
            _logger.LogWarning(
                "DeleteStockCategory failed. Category has stock items. Id: {Id}",
                request.Id);

            return BaseResponse.Fail("Bu kateqoriyada stok maddəsi var — silmək olmaz. Əvvəlcə maddələri başqa kateqoriyaya köçürün.");
        }

        var oldValues = JsonSerializer.Serialize(new
        {
            category.Id,
            category.Name,
            category.Description,
            category.IsActive,
            category.CompanyId,
            category.ParentId
        });

        _stockCategoryRepository.Delete(category);
        await _stockCategoryRepository.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(
            new AuditLogEntry
            {
                EntityName = "StockCategory",
                EntityId = category.Id.ToString(),
                ActionType = "Delete",
                OldValues = oldValues,
                NewValues = null,
                Message = $"Stok kateqoriyası silindi. Id: {category.Id}, Ad: {category.Name}",
                IsSuccess = true
            },
            cancellationToken);

        _logger.LogInformation(
            "Stock category deleted successfully. Id: {Id}",
            request.Id);

        return BaseResponse.Ok("Stok kateqoriyası silindi.");
    }
}