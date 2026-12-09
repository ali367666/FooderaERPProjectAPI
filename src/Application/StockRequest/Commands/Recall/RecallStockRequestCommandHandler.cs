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

namespace Application.StockRequests.Commands.Recall;

public class RecallStockRequestCommandHandler
    : IRequestHandler<RecallStockRequestCommand, BaseResponse>
{
    private readonly IStockRequestRepository _stockRequestRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<RecallStockRequestCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public RecallStockRequestCommandHandler(
        IStockRequestRepository stockRequestRepository,
        IUnitOfWork unitOfWork,
        IAuditLogService auditLogService,
        ILogger<RecallStockRequestCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _stockRequestRepository = stockRequestRepository;
        _unitOfWork = unitOfWork;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        RecallStockRequestCommand request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "RecallStockRequestCommand başladı. StockRequestId: {StockRequestId}",
            request.Id);

        var entity = await _stockRequestRepository.GetByIdAsync(
            request.Id,
            cancellationToken);

        if (entity is null || !_currentUserService.CanAccessCompany(entity.CompanyId))
        {
            _logger.LogWarning(
                "Stock request recall olunmadı. StockRequest tapılmadı. StockRequestId: {StockRequestId}",
                request.Id);

            return BaseResponse.Fail("Anbar sorğusu tapılmadı.");
        }

        if (entity.Status != StockRequestStatus.Submitted)
        {
            _logger.LogWarning(
                "Stock request recall olunmadı. Status uyğun deyil. StockRequestId: {StockRequestId}, CurrentStatus: {CurrentStatus}",
                request.Id,
                entity.Status);

            return BaseResponse.Fail("Yalnız göndərilmiş sorğu geri çağırıla bilər.");
        }

        var oldStatus = entity.Status;

        entity.Status = StockRequestStatus.Draft;

        _stockRequestRepository.Update(entity);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "StockRequest",
                    EntityId = entity.Id.ToString(),
                    ActionType = "Recall",
                    Message = $"Anbar sorğusu geri çağırıldı. Id: {entity.Id}, Köhnə status: {AzerbaijaniNames.Value(oldStatus)}, Yeni status: {AzerbaijaniNames.Value(entity.Status)}",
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
                "StockRequest recall audit log yazılarkən xəta baş verdi. StockRequestId: {StockRequestId}",
                entity.Id);
        }

        _logger.LogInformation(
            "Stock request uğurla recall olundu. StockRequestId: {StockRequestId}",
            entity.Id);

        return BaseResponse.Ok("Anbar sorğusu geri çağırıldı.");
    }
}