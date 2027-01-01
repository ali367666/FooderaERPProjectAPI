using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Commands.Cancel;

public class CancelOrderCommandHandler : IRequestHandler<CancelOrderCommand, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IOrderCancellationRepository _cancellationRepository;
    private readonly IRecipeStockDeductionService _recipeStockDeductionService;
    private readonly ICompanySettingsRepository _settingsRepository;

    public CancelOrderCommandHandler(
        IOrderRepository orderRepository,
        ICurrentUserService currentUserService,
        IOrderCancellationRepository cancellationRepository,
        IRecipeStockDeductionService recipeStockDeductionService,
        ICompanySettingsRepository settingsRepository)
    {
        _settingsRepository = settingsRepository;
        _orderRepository = orderRepository;
        _currentUserService = currentUserService;
        _cancellationRepository = cancellationRepository;
        _recipeStockDeductionService = recipeStockDeductionService;
    }

    public async Task<OrderResponse> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var userId = _currentUserService.UserId;

        var order = await _orderRepository.GetByIdAsync(request.OrderId, companyId, cancellationToken);
        if (order is null)
            throw new NotFoundException("Sifariş tapılmadı.");

        OrderGuards.EnsureNotBillLocked(order);

        if (order.Status is OrderStatus.Paid or OrderStatus.Cancelled)
            throw new BadRequestException("Ödənilmiş və ya ləğv edilmiş sifarişi ləğv etmək olmaz.");

        // Where the kitchen screen is not used, nobody there "starts" an order, so its state holds nothing back.
        var kitchenRequired = (await _settingsRepository.GetByCompanyIdAsync(companyId, cancellationToken))?.KitchenApprovalRequired ?? false;
        if (kitchenRequired && order.Status is OrderStatus.InPreparation or OrderStatus.Ready or OrderStatus.Served)
            throw new BadRequestException("Yalnız hələ hazırlanmağa başlamayan sifarişlər ləğv edilə bilər.");

        if (order.ProcessedByUserId.HasValue && order.ProcessedByUserId != userId)
            throw new BadRequestException("Bu sifarişi yalnız onu icra edən şəxs ləğv edə bilər.");

        var reason = OrderCancellations.Clean(request.Reason)
            ?? throw new BadRequestException("Sifarişi ləğv etmək üçün səbəb seçin.");
        await _cancellationRepository.AddAsync(
            OrderCancellations.ForOrder(order, reason, request.Note, userId), cancellationToken);

        // Products take their ingredients out of the warehouse the moment they are added; a cancelled
        // order never reached the kitchen, so every line puts its ingredients back.
        foreach (var line in order.Lines.DistinctBy(x => x.Id))
            await _recipeStockDeductionService.RestoreForOrderLineAsync(line, cancellationToken);

        order.Status = OrderStatus.Cancelled;
        order.ClosedAt = DateTime.UtcNow;
        order.ProcessedAt ??= DateTime.UtcNow;

        _orderRepository.Update(order);
        await _orderRepository.SaveChangesAsync(cancellationToken);

        var updatedOrder = await _orderRepository.GetByIdAsync(order.Id, companyId, cancellationToken);
        if (updatedOrder is null)
            throw new NotFoundException("Yenilənmiş sifariş tapılmadı.");

        return MapResponse(updatedOrder);
    }

    private static OrderResponse MapResponse(Domain.Entities.Order order)
    {
        return new OrderResponse
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            RestaurantId = order.RestaurantId,
            TableId = order.TableId,
            TableName = order.Table?.Name,
            WaiterId = order.WaiterId,
            WaiterName = order.Waiter != null ? $"{order.Waiter.FirstName} {order.Waiter.LastName}" : null,
            ProcessedByUserId = order.ProcessedByUserId,
            ProcessedByUserName = order.ProcessedByUser?.FullName,
            ProcessedAt = order.ProcessedAt,
            Status = order.Status.ToString(),
            Note = order.Note,
            GuestCount = order.GuestCount,
            CounterpartyId = order.CounterpartyId,
            CounterpartyName = order.Counterparty?.Name,
            CounterpartyDebtAmount = order.Counterparty?.CurrentDebtAmount,
            OpenedAt = order.OpenedAt,
            ClosedAt = order.ClosedAt,
            TotalAmount = Math.Max(0, order.Lines
                .DistinctBy(x => x.Id)
                .Where(x => x.Status != OrderLineStatus.Cancelled)
                .Sum(x => x.UnitPrice * x.Quantity) - order.DiscountAmount),
            DiscountCode = order.DiscountCode,
            DiscountAmount = order.DiscountAmount,
            ServiceChargeAmount = order.ServiceChargeAmount,
            ServiceChargePercent = order.ServiceChargePercent,
            TableHourlyRate = order.Table?.HourlyRate,
            TableRentalStartedAt = order.TableRentalStartedAt,
            TableRentalStoppedAt = order.TableRentalStoppedAt,
            TableRentalPausedAt = order.TableRentalPausedAt,
            TableRentalAmount = order.TableRentalAmount,
            HoldUntilUtc = order.HoldUntilUtc,
            BillPrintedAt = order.BillPrintedAt,
            IsBillLocked = order.IsBillLocked,
            IsDelivery = order.IsDelivery,
            IsBanquet = order.IsBanquet,
            DeliveryAddress = order.DeliveryAddress,
            DeliveryPhone = order.DeliveryPhone,
            DeliveryDriverEmployeeId = order.DeliveryDriverEmployeeId,
            DeliveryDriverName = order.DeliveryDriverEmployee != null ? $"{order.DeliveryDriverEmployee.FirstName} {order.DeliveryDriverEmployee.LastName}" : null,
            Lines = order.Lines.DistinctBy(x => x.Id).Select(x => new OrderLineResponse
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
