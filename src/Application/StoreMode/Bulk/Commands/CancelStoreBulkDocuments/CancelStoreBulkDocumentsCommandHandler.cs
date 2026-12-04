using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Cash.Commands.CancelStoreExpense;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Trade.Dtos.Request;
using Application.StoreMode.Sales.Commands.CancelStoreSale;
using Application.StoreMode.Trade.Commands.CancelStorePurchase;
using Application.StoreMode.Trade.Commands.ReverseStoreCustomerPayment;
using Application.StoreMode.Trade.Commands.ReverseStoreSupplierPayment;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreInventory;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreTransfer;
using Application.StoreMode.Bulk.Dtos.Response;
using Application.StoreMode.Bulk.Models;
using Domain.Constants;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Bulk.Commands.CancelStoreBulkDocuments;

/// <summary>
/// Cancels the chosen documents one by one with the same command as their own page, so stock, money, approvals and
/// every other rule apply exactly as there.
/// </summary>
public class CancelStoreBulkDocumentsCommandHandler
    : IRequestHandler<CancelStoreBulkDocumentsCommand, List<StoreBulkResultResponse>>
{
    private readonly IStoreBulkRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly IMediator _mediator;

    public CancelStoreBulkDocumentsCommandHandler(
        IStoreBulkRepository repository, ICurrentUserService currentUser, IMediator mediator)
    {
        _repository = repository;
        _currentUser = currentUser;
        _mediator = mediator;
    }

    public async Task<List<StoreBulkResultResponse>> Handle(
        CancelStoreBulkDocumentsCommand command, CancellationToken ct)
    {
        var reason = command.Request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason))
            throw new BadRequestException("Ləğv səbəbi yazılmalıdır.");

        var records = await StoreBulkSelection.LoadAsync(
            _repository, _currentUser.CompanyId, command.Request.Items, _currentUser.UserId, ct);

        var results = new List<StoreBulkResultResponse>();
        foreach (var record in records)
        {
            var result = new StoreBulkResultResponse { Type = record.Type, Id = record.Id, Title = record.Title };
            results.Add(result);

            if (!record.CanCancel)
            {
                result.Message = "Bu obyekt ləğv edilmir (artıq ləğv edilib və ya ləğvi yoxdur).";
                continue;
            }

            // The bulk page must not open a cancellation the person could not do on the document's own page.
            var permission = PermissionFor(record.Type);
            if (!_currentUser.IsSuperAdmin && !_currentUser.HasPermission(permission))
            {
                result.Message = "Bu sənədi ləğv etmək icazəniz yoxdur.";
                continue;
            }

            try
            {
                await CancelAsync(record, reason, ct);
                result.Success = true;
            }
            catch (Exception ex) when (ex is BadRequestException or NotFoundException)
            {
                result.Message = ex.Message;
            }
        }

        return results;
    }

    private static string PermissionFor(StoreBulkObjectType type) => type switch
    {
        StoreBulkObjectType.Sales => AppPermissions.StoreSaleCancel,
        StoreBulkObjectType.Purchases => AppPermissions.StorePurchaseConfirm,
        StoreBulkObjectType.Transfers => AppPermissions.StoreTransferManage,
        StoreBulkObjectType.Inventories => AppPermissions.StoreInventoryManage,
        StoreBulkObjectType.Expenses => AppPermissions.StoreCashMovementOut,
        StoreBulkObjectType.CustomerPayments => AppPermissions.StoreCustomerPay,
        _ => AppPermissions.StoreSupplierPay
    };

    private Task CancelAsync(StoreBulkRecord record, string reason, CancellationToken ct) => record.Type switch
    {
        StoreBulkObjectType.Sales =>
            _mediator.Send(new CancelStoreSaleCommand(record.Id, new CancelStoreSaleRequest { Reason = reason }), ct),
        StoreBulkObjectType.Purchases =>
            _mediator.Send(new CancelStorePurchaseCommand(record.Id, new CancelStorePurchaseRequest { Reason = reason }), ct),
        StoreBulkObjectType.Transfers => _mediator.Send(new CancelStoreTransferCommand(record.Id), ct),
        StoreBulkObjectType.Inventories => _mediator.Send(new CancelStoreInventoryCommand(record.Id), ct),
        StoreBulkObjectType.Expenses => _mediator.Send(new CancelStoreExpenseCommand(record.Id, reason), ct),
        StoreBulkObjectType.CustomerPayments => _mediator.Send(
            new ReverseStoreCustomerPaymentCommand(record.Id, new ReverseStorePaymentRequest { Reason = reason }), ct),
        _ => _mediator.Send(
            new ReverseStoreSupplierPaymentCommand(record.Id, new ReverseStorePaymentRequest { Reason = reason }), ct)
    };
}
