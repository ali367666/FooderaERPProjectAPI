using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Notifications;
using Application.StoreMode.Stock.Commands.AdjustStoreStock;
using Application.StoreMode.Trade.Commands.CancelStorePurchase;
using Application.StoreMode.Trade.Commands.ConfirmStorePurchase;
using Application.StoreMode.Trade.Commands.SaveStorePurchase;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreTransfer;
using Application.StoreMode.WarehouseOps.Commands.SubmitStoreTransfer;
using Domain.Constants;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Notifications;

/// <summary>
/// The store counterpart of the restaurant's stock notifications: purchases, transfer requests and goods
/// taken out of stock. Shipping, receiving and stock counts announce themselves in their own handlers.
/// A failed notification never fails the command.
/// </summary>
public sealed class StoreWarehouseNotificationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly StoreNotifier _store;
    private readonly StockNotifier _notifier;
    private readonly IStockAlertRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<StoreWarehouseNotificationBehavior<TRequest, TResponse>> _logger;

    public StoreWarehouseNotificationBehavior(
        StoreNotifier store,
        StockNotifier notifier,
        IStockAlertRepository repository,
        ICurrentUserService currentUser,
        ILogger<StoreWarehouseNotificationBehavior<TRequest, TResponse>> logger)
    {
        _store = store;
        _notifier = notifier;
        _repository = repository;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        var response = await next();

        try
        {
            await NotifyAsync(request, response, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Store warehouse notification failed after {Request}", typeof(TRequest).Name);
        }

        return response;
    }

    private async Task NotifyAsync(TRequest request, TResponse response, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;

        switch (request, (object?)response)
        {
            case (SaveStorePurchaseCommand { Id: null }, StorePurchaseResponse purchase):
                await _store.NotifyHoldersAsync(
                    AppPermissions.StorePurchaseConfirm, "Təsdiq gözləyən mal alışı",
                    $"{purchase.DocumentNo} ({purchase.WarehouseName}) nömrəli alış təsdiq gözləyir.",
                    "StorePurchase", purchase.Id, "StorePurchase", ct);
                break;

            case (ConfirmStorePurchaseCommand, StorePurchaseResponse purchase):
                await _notifier.NotifyUserAsync(
                    await _repository.GetStorePurchaseCreatorAsync(purchase.Id, companyId, ct), companyId,
                    "Mal alışı təsdiqləndi",
                    $"{purchase.DocumentNo} nömrəli alış təsdiqləndi, anbar yeniləndi.",
                    "StorePurchase", purchase.Id, ct);
                break;

            case (CancelStorePurchaseCommand, StorePurchaseResponse purchase):
                await _notifier.NotifyUserAsync(
                    await _repository.GetStorePurchaseCreatorAsync(purchase.Id, companyId, ct), companyId,
                    "Mal alışı ləğv edildi",
                    $"{purchase.DocumentNo} nömrəli alış ləğv edildi.",
                    "StorePurchase", purchase.Id, ct);
                break;

            case (SubmitStoreTransferCommand, StoreTransferResponse transfer):
                await _store.NotifyHoldersAsync(
                    AppPermissions.StoreTransferShip, "Təsdiq gözləyən transfer",
                    $"{transfer.DocumentNo}: {transfer.FromWarehouseName} → {transfer.ToWarehouseName} göndəriş gözləyir.",
                    "StoreTransfer", transfer.Id, "StoreTransfer", ct);
                break;

            case (CancelStoreTransferCommand, StoreTransferResponse transfer):
                await _notifier.NotifyUserAsync(
                    await _repository.GetStoreTransferCreatorAsync(transfer.Id, companyId, ct), companyId,
                    "Transfer ləğv edildi",
                    $"{transfer.DocumentNo} nömrəli transfer ləğv edildi.",
                    "StoreTransfer", transfer.Id, ct);
                break;

            case (AdjustStoreStockCommand { Request: var adjust }, StoreStockBalanceResponse balance)
                when adjust.Type != StoreStockMovementType.AdjustmentIncrease:
                await _store.NotifyHoldersAsync(
                    AppPermissions.StoreReportView, "Anbardan mal silindi",
                    $"\"{balance.ProductName}\" ({balance.WarehouseName}) anbardan silindi. Miqdar: {adjust.Quantity:0.##}. Səbəb: {adjust.Reason.Trim()}",
                    "StoreStockAdjustment", adjust.ProductId, "StoreProduct", ct);
                break;
        }
    }
}
