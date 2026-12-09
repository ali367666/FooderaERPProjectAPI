using Application.Common.Interfaces;
using Application.Common.Helpers;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.WarehouseStock.Commands.UpdateDocument;

public class UpdateWarehouseStockDocumentCommandHandler
    : IRequestHandler<UpdateWarehouseStockDocumentCommand, BaseResponse>
{
    private readonly IWarehouseStockDocumentRepository _documentRepository;
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly IStockItemRepository _stockItemRepository;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<UpdateWarehouseStockDocumentCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public UpdateWarehouseStockDocumentCommandHandler(
        IWarehouseStockDocumentRepository documentRepository,
        IWarehouseRepository warehouseRepository,
        IStockItemRepository stockItemRepository,
        IAuditLogService auditLogService,
        ILogger<UpdateWarehouseStockDocumentCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _documentRepository = documentRepository;
        _warehouseRepository = warehouseRepository;
        _stockItemRepository = stockItemRepository;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        UpdateWarehouseStockDocumentCommand request,
        CancellationToken cancellationToken)
    {
        var req = request.Request;

        var document = await _documentRepository.GetByIdWithLinesAsync(request.Id, cancellationToken);
        if (document is null || !_currentUserService.CanAccessCompany(document.CompanyId))
        {
            return BaseResponse.Fail("Mədaxil sənədi tapılmadı.");
        }

        if (document.Status != WarehouseStockDocumentStatus.Draft)
        {
            return BaseResponse.Fail("Yalnız qaralama sənəd dəyişdirilə bilər.");
        }

        var warehouse = await _warehouseRepository.GetByIdAsync(req.WarehouseId, cancellationToken);
        if (warehouse is null)
        {
            return BaseResponse.Fail("Anbar tapılmadı.");
        }

        if (warehouse.CompanyId != document.CompanyId)
        {
            return BaseResponse.Fail("Anbar bu sənədin şirkətinə aid deyil.");
        }

        if (req.Lines is null || req.Lines.Count == 0)
        {
            return BaseResponse.Fail("Ən azı bir sətir əlavə edin.");
        }

        var stockItemIds = req.Lines.Select(l => l.StockItemId).ToList();
        if (stockItemIds.Count != stockItemIds.Distinct().Count())
        {
            return BaseResponse.Fail("Eyni məhsul bir sənəddə iki dəfə yazıla bilməz.");
        }

        var stockItemsById = new Dictionary<int, Domain.Entities.WarehouseAndStock.StockItem>();
        foreach (var line in req.Lines)
        {
            if (line.Quantity <= 0)
            {
                return BaseResponse.Fail("Hər sətirdə miqdar 0-dan böyük olmalıdır.");
            }

            var item = await _stockItemRepository.GetByIdAsync(line.StockItemId, cancellationToken);
            if (item is null)
            {
                return BaseResponse.Fail($"Stok məhsulu tapılmadı (Id: {line.StockItemId}).");
            }

            if (item.CompanyId != warehouse.CompanyId)
            {
                return BaseResponse.Fail("Anbar və məhsullar eyni şirkətə aid olmalıdır.");
            }

            stockItemsById[line.StockItemId] = item;
        }

        document.WarehouseId = warehouse.Id;

        foreach (var line in document.Lines.ToList())
        {
            document.Lines.Remove(line);
        }

        foreach (var l in req.Lines)
        {
            document.Lines.Add(new WarehouseStockLine
            {
                CompanyId = document.CompanyId,
                WarehouseStockDocumentId = document.Id,
                StockItemId = l.StockItemId,
                Quantity = l.Quantity,
                UnitId = (int)stockItemsById[l.StockItemId].Unit
            });
        }

        _documentRepository.Update(document);
        await _documentRepository.SaveChangesAsync(cancellationToken);

        await _auditLogService.LogAsync(new AuditLogEntry
        {
            EntityName = "WarehouseStockDocument",
            EntityId = document.Id.ToString(),
            ActionType = "Update",
            NewValues = AuditLogJsonHelper.ToJson(new
            {
                document.WarehouseId,
                LineCount = document.Lines.Count
            }),
            Message = "Mədaxil sənədi yeniləndi.",
            CompanyId = document.CompanyId,
            IsSuccess = true
        }, cancellationToken);

        _logger.LogInformation("UpdateWarehouseStockDocument completed. Id: {Id}", document.Id);

        return BaseResponse.Ok("Mədaxil sənədi yeniləndi.");
    }
}
