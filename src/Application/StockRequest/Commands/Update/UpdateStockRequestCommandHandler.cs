using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.StockRequests.Commands.Update;

public class UpdateStockRequestCommandHandler
    : IRequestHandler<UpdateStockRequestCommand, BaseResponse>
{
    private readonly IStockRequestRepository _stockRequestRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditLogService _auditLogService;
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly IStockItemRepository _stockItemRepository;
    private readonly ILogger<UpdateStockRequestCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public UpdateStockRequestCommandHandler(
        IStockRequestRepository stockRequestRepository,
        IUnitOfWork unitOfWork,
        IAuditLogService auditLogService,
        IWarehouseRepository warehouseRepository,
        IStockItemRepository stockItemRepository,
        ILogger<UpdateStockRequestCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _stockRequestRepository = stockRequestRepository;
        _unitOfWork = unitOfWork;
        _auditLogService = auditLogService;
        _warehouseRepository = warehouseRepository;
        _stockItemRepository = stockItemRepository;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        UpdateStockRequestCommand request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "UpdateStockRequestCommand başladı. StockRequestId: {StockRequestId}",
            request.Id);

        var entity = await _stockRequestRepository.GetByIdWithLinesAsync(
            request.Id,
            cancellationToken);

        if (entity is null || !_currentUserService.CanAccessCompany(entity.CompanyId))
        {
            _logger.LogWarning(
                "Stock request update olunmadı. StockRequest tapılmadı. StockRequestId: {StockRequestId}",
                request.Id);

            return BaseResponse.Fail("Anbar sorğusu tapılmadı.");
        }

        if (entity.Status != StockRequestStatus.Draft)
        {
            _logger.LogWarning(
                "Stock request update olunmadı. Status uyğun deyil. StockRequestId: {StockRequestId}, CurrentStatus: {CurrentStatus}",
                entity.Id,
                entity.Status);

            return BaseResponse.Fail("Yalnız qaralama sorğu dəyişdirilə bilər.");
        }

        if (request.Request.RequestingWarehouseId == request.Request.SupplyingWarehouseId)
            return BaseResponse.Fail("Sorğu edən və təchiz edən anbar eyni ola bilməz.");

        if (request.Request.Lines is null || !request.Request.Lines.Any())
            return BaseResponse.Fail("Sorğuda ən azı bir sətir olmalıdır.");

        var problem = await StockRequestReferenceCheck.FindProblemAsync(
            _warehouseRepository, _stockItemRepository, entity.CompanyId,
            request.Request.RequestingWarehouseId, request.Request.SupplyingWarehouseId,
            request.Request.Lines.Select(x => x.StockItemId), cancellationToken);
        if (problem is not null)
            return BaseResponse.Fail(problem);

        // Refuse an unknown line before touching anything, so a failed update leaves the request as it was.
        var unknownLine = request.Request.Lines
            .Where(x => x.Id.HasValue && entity.Lines.All(l => l.Id != x.Id.Value))
            .Select(x => x.Id!.Value)
            .FirstOrDefault();
        if (unknownLine != 0)
            return BaseResponse.Fail($"Sorğunun {unknownLine} nömrəli sətri tapılmadı.");

        var oldRequestingWarehouseId = entity.RequestingWarehouseId;
        var oldSupplyingWarehouseId = entity.SupplyingWarehouseId;
        var oldNote = entity.Note;
        var oldStatus = entity.Status;
        var oldLineCount = entity.Lines.Count;

        entity.RequestingWarehouseId = request.Request.RequestingWarehouseId;
        entity.SupplyingWarehouseId = request.Request.SupplyingWarehouseId;
        entity.Note = request.Request.Note;

        var incomingLines = request.Request.Lines;

        var incomingLineIds = incomingLines
            .Where(x => x.Id.HasValue)
            .Select(x => x.Id!.Value)
            .ToHashSet();

        var existingLines = entity.Lines.ToList();

        var linesToRemove = existingLines
            .Where(x => !incomingLineIds.Contains(x.Id))
            .ToList();

        foreach (var line in linesToRemove)
        {
            entity.Lines.Remove(line);
        }

        foreach (var incomingLine in incomingLines)
        {
            if (incomingLine.Id.HasValue)
            {
                var existingLine = existingLines
                    .FirstOrDefault(x => x.Id == incomingLine.Id.Value);

                if (existingLine is null)
                {
                    _logger.LogWarning(
                        "Stock request update olunmadı. Line tapılmadı. StockRequestId: {StockRequestId}, LineId: {LineId}",
                        entity.Id,
                        incomingLine.Id.Value);

                    return BaseResponse.Fail($"Sorğunun {incomingLine.Id.Value} nömrəli sətri tapılmadı.");
                }

                existingLine.StockItemId = incomingLine.StockItemId;
                existingLine.Quantity = incomingLine.Quantity;
            }
            else
            {
                entity.Lines.Add(new Domain.Entities.WarehouseAndStock.StockRequestLine
                {
                    CompanyId = entity.CompanyId,
                    StockItemId = incomingLine.StockItemId,
                    Quantity = incomingLine.Quantity
                });
            }
        }

        _stockRequestRepository.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "StockRequest",
                    EntityId = entity.Id.ToString(),
                    ActionType = "Update",
                    Message = $"Anbar sorğusu yeniləndi. Id: {entity.Id}, Köhnə sorğu edən anbar: {oldRequestingWarehouseId}, Yeni sorğu edən anbar: {entity.RequestingWarehouseId}, Köhnə təchiz edən anbar: {oldSupplyingWarehouseId}, Yeni təchiz edən anbar: {entity.SupplyingWarehouseId}, Köhnə qeyd: {oldNote}, Yeni qeyd: {entity.Note}, Status: {AzerbaijaniNames.Value(oldStatus)}, Köhnə sətir sayı: {oldLineCount}, Yeni sətir sayı: {entity.Lines.Count}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "StockRequest üçün audit log yazıldı. StockRequestId: {StockRequestId}",
                entity.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "StockRequest update audit log yazılarkən xəta baş verdi. StockRequestId: {StockRequestId}",
                entity.Id);
        }

        _logger.LogInformation(
            "Stock request uğurla yeniləndi. StockRequestId: {StockRequestId}",
            entity.Id);

        return BaseResponse.Ok("Anbar sorğusu yeniləndi.");
    }
}