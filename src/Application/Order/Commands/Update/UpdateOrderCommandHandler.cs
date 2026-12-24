using Application.Common.Helpers;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Orders.Dtos;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Orders.Commands.Update;

public class UpdateOrderCommandHandler : IRequestHandler<UpdateOrderCommand, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IRestaurantTableRepository _restaurantTableRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<UpdateOrderCommandHandler> _logger;

    public UpdateOrderCommandHandler(
        IOrderRepository orderRepository,
        IRestaurantTableRepository restaurantTableRepository,
        IEmployeeRepository employeeRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ILogger<UpdateOrderCommandHandler> logger)
    {
        _orderRepository = orderRepository;
        _restaurantTableRepository = restaurantTableRepository;
        _employeeRepository = employeeRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<OrderResponse> Handle(UpdateOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        _logger.LogInformation(
            "UpdateOrderCommand başladı. OrderId: {OrderId}, CompanyId: {CompanyId}",
            request.Request.Id,
            companyId);

        var order = await _orderRepository.GetByIdAsync(
            request.Request.Id,
            companyId,
            cancellationToken);

        if (order is null)
        {
            _logger.LogWarning(
                "Order update olunmadı. Sifariş tapılmadı. OrderId: {OrderId}",
                request.Request.Id);

            throw new NotFoundException("Sifariş tapılmadı.");
        }

        var table = await _restaurantTableRepository.GetByIdAsync(
            request.Request.TableId,
            companyId,
            cancellationToken);

        if (table is null)
        {
            _logger.LogWarning(
                "Order update olunmadı. Masa tapılmadı. TableId: {TableId}",
                request.Request.TableId);

            throw new NotFoundException("Masa tapılmadı.");
        }

        // The branch of an order is the branch of its table: a request cannot file it under another branch (or another company's).
        if (table.RestaurantId != request.Request.RestaurantId)
            throw new BadRequestException("Masa bu filiala aid deyil.");

        var waiter = await _employeeRepository.GetByIdAsync(
            request.Request.WaiterId,
            companyId,
            cancellationToken);

        if (waiter is null || !_currentUserService.CanAccessCompany(waiter.CompanyId))
        {
            _logger.LogWarning(
                "Order update olunmadı. Garson tapılmadı. WaiterId: {WaiterId}",
                request.Request.WaiterId);

            throw new NotFoundException("Garson tapılmadı.");
        }

        var oldValues = JsonSerializer.Serialize(new
        {
            order.Id,
            order.OrderNumber,
            order.RestaurantId,
            order.TableId,
            order.WaiterId,
            order.Status,
            order.Note,
            order.OpenedAt,
            order.ClosedAt,
            order.TotalAmount
        });

        if (!string.IsNullOrWhiteSpace(request.Request.Status))
        {
            if (!Enum.TryParse<OrderStatus>(request.Request.Status, true, out var parsedStatus))
            {
                _logger.LogWarning(
                    "Order update olunmadı. Status yanlışdır. OrderId: {OrderId}, Status: {Status}",
                    order.Id,
                    request.Request.Status);

                throw new BadRequestException("Order status düzgün deyil.");
            }

            // "Paid" is only ever set by a payment, and a paid order's status never goes back.
            if (parsedStatus != order.Status)
            {
                if (order.IsPaid || order.Status == OrderStatus.Paid)
                    throw new BadRequestException("Ödənilmiş sifarişin statusu dəyişdirilə bilməz.");
                if (parsedStatus == OrderStatus.Paid)
                    throw new BadRequestException("Sifariş yalnız ödəniş edildikdə 'Paid' statusuna keçir.");

                order.Status = parsedStatus;

                if (parsedStatus == OrderStatus.Cancelled)
                    order.ClosedAt = DateTime.UtcNow;
                else
                    order.ClosedAt = null;
            }
        }

        order.RestaurantId = request.Request.RestaurantId;
        order.TableId = request.Request.TableId;
        order.WaiterId = request.Request.WaiterId;
        order.Note = string.IsNullOrWhiteSpace(request.Request.Note)
            ? null
            : request.Request.Note.Trim();

        _orderRepository.Update(order);
        await _orderRepository.SaveChangesAsync(cancellationToken);

        var updatedOrder = await _orderRepository.GetByIdAsync(
            order.Id,
            companyId,
            cancellationToken);

        if (updatedOrder is null)
        {
            _logger.LogWarning(
                "Yenilənmiş sifariş tapılmadı. OrderId: {OrderId}",
                order.Id);

            throw new NotFoundException("Yenilənmiş sifariş tapılmadı.");
        }

        var newValues = JsonSerializer.Serialize(new
        {
            updatedOrder.Id,
            updatedOrder.OrderNumber,
            updatedOrder.RestaurantId,
            updatedOrder.TableId,
            updatedOrder.WaiterId,
            updatedOrder.Status,
            updatedOrder.Note,
            updatedOrder.OpenedAt,
            updatedOrder.ClosedAt,
            updatedOrder.TotalAmount
        });

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "Order",
                    EntityId = updatedOrder.Id.ToString(),
                    ActionType = "Update",
                    OldValues = oldValues,
                    NewValues = newValues,
                    Message = $"Sifariş yeniləndi. Id: {updatedOrder.Id}, Sifariş nömrəsi: {updatedOrder.OrderNumber}, Status: {AzerbaijaniNames.Value(updatedOrder.Status)}, Masa: {updatedOrder.TableId}, Ofisiant: {updatedOrder.WaiterId}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "Order üçün audit log yazıldı. OrderId: {OrderId}",
                updatedOrder.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "Order update audit log yazılarkən xəta baş verdi. OrderId: {OrderId}",
                updatedOrder.Id);
        }

        _logger.LogInformation(
            "Order uğurla yeniləndi. OrderId: {OrderId}, CompanyId: {CompanyId}",
            updatedOrder.Id,
            companyId);

        return new OrderResponse
        {
            Id = updatedOrder.Id,
            OrderNumber = updatedOrder.OrderNumber,
            RestaurantId = updatedOrder.RestaurantId,
            TableId = updatedOrder.TableId,
            TableName = updatedOrder.Table?.Name,
            WaiterId = updatedOrder.WaiterId,
            WaiterName = updatedOrder.Waiter != null
                ? $"{updatedOrder.Waiter.FirstName} {updatedOrder.Waiter.LastName}"
                : null,
            ProcessedByUserId = updatedOrder.ProcessedByUserId,
            ProcessedByUserName = updatedOrder.ProcessedByUser?.FullName,
            ProcessedAt = updatedOrder.ProcessedAt,
            Status = updatedOrder.Status.ToString(),
            Note = updatedOrder.Note,
            GuestCount = updatedOrder.GuestCount,
            CounterpartyId = updatedOrder.CounterpartyId,
            CounterpartyName = updatedOrder.Counterparty?.Name,
            CounterpartyDebtAmount = updatedOrder.Counterparty?.CurrentDebtAmount,
            OpenedAt = updatedOrder.OpenedAt,
            ClosedAt = updatedOrder.ClosedAt,
            TotalAmount = Math.Max(0, updatedOrder.Lines
                .DistinctBy(x => x.Id)
                .Where(x => x.Status != OrderLineStatus.Cancelled)
                .Sum(x => x.UnitPrice * x.Quantity) - updatedOrder.DiscountAmount),
            DiscountCode = updatedOrder.DiscountCode,
            DiscountAmount = updatedOrder.DiscountAmount,
            ServiceChargeAmount = updatedOrder.ServiceChargeAmount,
            ServiceChargePercent = updatedOrder.ServiceChargePercent,
            TableHourlyRate = updatedOrder.Table?.HourlyRate,
            TableRentalStartedAt = updatedOrder.TableRentalStartedAt,
            TableRentalStoppedAt = updatedOrder.TableRentalStoppedAt,
            TableRentalPausedAt = updatedOrder.TableRentalPausedAt,
            TableRentalAmount = updatedOrder.TableRentalAmount,
            HoldUntilUtc = updatedOrder.HoldUntilUtc,
            BillPrintedAt = updatedOrder.BillPrintedAt,
            IsBillLocked = updatedOrder.IsBillLocked,
            IsDelivery = updatedOrder.IsDelivery,
            IsBanquet = updatedOrder.IsBanquet,
            DeliveryAddress = updatedOrder.DeliveryAddress,
            DeliveryPhone = updatedOrder.DeliveryPhone,
            DeliveryDriverEmployeeId = updatedOrder.DeliveryDriverEmployeeId,
            DeliveryDriverName = updatedOrder.DeliveryDriverEmployee != null ? $"{updatedOrder.DeliveryDriverEmployee.FirstName} {updatedOrder.DeliveryDriverEmployee.LastName}" : null,
            Lines = updatedOrder.Lines.DistinctBy(x => x.Id).Select(x => new OrderLineResponse
            {
                Id = x.Id,
                MenuItemId = x.MenuItemId,
                MenuItemName = x.DisplayName,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                LineTotal = x.LineTotal,
                HoldUntilUtc = x.HoldUntilUtc,
                KitchenPrintedAt = x.KitchenPrintedAt,
                ConfirmedAt = x.ConfirmedAt,
                TimeBasedStartedAt = x.TimeBasedStartedAt,
                TimeBasedStoppedAt = x.TimeBasedStoppedAt,
                IsTimeBased = x.MenuItem.IsTimeBased,
                IsWeightBased = Application.Common.Helpers.OrderLinePricing.IsWeightBased(x.MenuItem.UnitId),
                IsGift = x.IsGift,
                DiscountAmount = x.DiscountAmount,
                Note = x.Note,
                Status = x.Status.ToString()
            }).ToList()
        };
    }
}