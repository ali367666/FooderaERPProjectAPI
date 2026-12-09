using Application.Notifications;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using Domain.Enums;
using MediatR;

namespace Application.StockPurchase.Commands.Reject;

public class RejectStockPurchaseCommandHandler
    : IRequestHandler<RejectStockPurchaseCommand, BaseResponse>
{
    private readonly IStockPurchaseRepository _purchaseRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;

    private readonly StockNotifier _notifier;
    public RejectStockPurchaseCommandHandler(
        IStockPurchaseRepository purchaseRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        StockNotifier notifier)
    {
        _notifier = notifier;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _purchaseRepository = purchaseRepository;
    }

    public async Task<BaseResponse> Handle(RejectStockPurchaseCommand request, CancellationToken cancellationToken)
    {
        var purchase = await _purchaseRepository.GetByIdAsync(request.Id, cancellationToken);

        if (purchase is null || !_currentUserService.CanAccessCompany(purchase.CompanyId))
            return new BaseResponse { Success = false, Message = "Stok alışı tapılmadı." };

        if (purchase.Status != StockPurchaseStatus.Pending)
            return new BaseResponse { Success = false, Message = "Yalnız gözləmədəki alışlar rədd edilə bilər." };

        purchase.Status = StockPurchaseStatus.Rejected;
        purchase.LastModifiedByUserId = _currentUserService.UserId;
        purchase.LastModifiedAtUtc = DateTime.UtcNow;
        _purchaseRepository.Update(purchase);
        await _purchaseRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(new AuditLogEntry
            {
                EntityName = "StockPurchase",
                EntityId = purchase.Id.ToString(),
                ActionType = "Reject",
                Message = $"Stok alışı {purchase.DocumentNo} rədd edildi. İstifadəçi: {_currentUserService.UserId}",
                IsSuccess = true
            }, cancellationToken);
        }
        catch
        {
            // audit log failures must not block the operation
        }

        await _notifier.NotifyUserAsync(
            purchase.CreatedByUserId, purchase.CompanyId,
            "Mal alışı rədd edildi",
            $"{purchase.DocumentNo} nömrəli alış rədd edildi.",
            "StockPurchase", purchase.Id, cancellationToken);

        return new BaseResponse { Success = true, Message = "Stok alışı rədd edildi." };
    }
}
