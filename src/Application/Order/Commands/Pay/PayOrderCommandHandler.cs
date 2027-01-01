using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Orders.Dtos;
using Application.Orders.Dtos.Request;
using Domain.Enums;
using MediatR;

namespace Application.Orders.Commands.Pay;

public class PayOrderCommandHandler : IRequestHandler<PayOrderCommand, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IRecipeStockDeductionService _recipeStockDeductionService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IOrderPaymentRepository _paymentRepository;
    private readonly IOrderPaymentService _paymentService;
    private readonly ICounterpartyRepository _counterpartyRepository;
    private readonly ICompanySettingsRepository _settingsRepository;

    public PayOrderCommandHandler(
        IOrderRepository orderRepository,
        IRecipeStockDeductionService recipeStockDeductionService,
        ICurrentUserService currentUserService,
        IOrderPaymentRepository paymentRepository,
        IOrderPaymentService paymentService,
        ICounterpartyRepository counterpartyRepository,
        ICompanySettingsRepository settingsRepository)
    {
        _settingsRepository = settingsRepository;
        _orderRepository = orderRepository;
        _recipeStockDeductionService = recipeStockDeductionService;
        _currentUserService = currentUserService;
        _paymentRepository = paymentRepository;
        _paymentService = paymentService;
        _counterpartyRepository = counterpartyRepository;
    }

    public async Task<OrderResponse> Handle(PayOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _orderRepository.GetByIdWithLinesAsync(request.OrderId, cancellationToken);
        if (order is null || !_currentUserService.CanAccessCompany(order.CompanyId))
            throw new NotFoundException("Sifariş tapılmadı.");

        if (order.IsPaid || order.Status == OrderStatus.Paid)
            throw new BadRequestException("Bu sifariş artıq ödənilib.");

        var kitchenApproval = (await _settingsRepository.GetByCompanyIdAsync(order.CompanyId, cancellationToken))?.KitchenApprovalRequired ?? false;
        if (!Application.Orders.Services.OrderPayability.CanPay(order.Status, kitchenApproval))
            throw new BadRequestException(Application.Orders.Services.OrderPayability.RefusalMessage(order.Status, kitchenApproval));

        // Payment ends the table-rental timer (a paused one ends where it paused) and fixes the amount.
        Application.Common.Helpers.TableRentalClock.Stop(order, DateTime.UtcNow);

        if (!Enum.TryParse<PaymentMethod>(request.Request.PaymentMethod, true, out var paymentMethod))
            throw new BadRequestException("Ödəniş üsulunu seçin.");

        PaymentMethod? remainderMethod = null;
        if (!string.IsNullOrWhiteSpace(request.Request.RemainderPaymentMethod))
        {
            if (!Enum.TryParse<PaymentMethod>(request.Request.RemainderPaymentMethod, true, out var parsedRemainder))
                throw new BadRequestException("Qalan məbləğ üçün ödəniş üsulu düzgün deyil.");
            remainderMethod = parsedRemainder;
        }

        // Some guests already paid their share (this payment settles whatever is left), or the bill is split over two methods
        // ("10 in cash, the rest by card"): both go through the part-payment service, which records each method on its own.
        if (remainderMethod is not null || await _paymentRepository.AnyForOrderAsync(order.Id, cancellationToken))
        {
            await _paymentService.PayAsync(
                order, null, null, paymentMethod, request.Request.PaidAmount, request.Request.IsFiscal, request.Request.BankId, cancellationToken,
                remainderMethod, request.Request.RemainderBankId);
            return BuildResponse(order);
        }

        foreach (var line in order.Lines)
            line.LineTotal = OrderLinePricing.ComputeLineTotal(line);

        var subtotal = order.Lines
            .DistinctBy(x => x.Id)
            .Where(x => x.Status != OrderLineStatus.Cancelled)
            .Sum(x => x.LineTotal);

        // Discount (if any) was locked in by ApplyDiscountToOrderCommand before payment
        OrderTotals.Apply(order, subtotal);
        // The service charge: the percentage the order was opened with, or the sum recorded by hand ("Servis haqqı qeyd etmək").
        var serviceCharge = order.ServiceChargeAmount is > 0 ? order.ServiceChargeAmount : null;
        var totalAmount = Math.Max(0, subtotal - order.DiscountAmount + (serviceCharge ?? 0) + (order.TableRentalAmount ?? 0));

        var bank = paymentMethod == PaymentMethod.Card
            ? await PaymentBankResolver.RequireAsync(_counterpartyRepository, order.CompanyId, request.Request.BankId, cancellationToken)
            : null;

        if (paymentMethod == PaymentMethod.Credit)
        {
            if (order.CounterpartyId is null || order.Counterparty is null)
                throw new BadRequestException("Borca yazmaq üçün əvvəlcə müştəri seçilməlidir.");
        }
        else if (request.Request.PaidAmount < totalAmount)
        {
            throw new BadRequestException("Ödənilən məbləğ ümumi məbləğdən az ola bilməz.");
        }

        var nonKitchenLines = order.Lines
            .Where(x =>
                x.Status != OrderLineStatus.Cancelled &&
                (x.MenuItem?.PreparationType ?? x.PreparationType) != PreparationType.Kitchen)
            .ToList();
        foreach (var line in nonKitchenLines.Where(x => !x.IsStockDeducted))
        {
            await _recipeStockDeductionService.DeductForOrderLineAsync(line, cancellationToken);
        }

        order.TotalAmount = totalAmount;
        order.ServiceChargeAmount = serviceCharge;
        order.IsPaid = true;
        order.PaidAt = DateTime.UtcNow;
        order.PaymentMethod = paymentMethod;
        order.BankCounterpartyId = bank?.Id;
        order.IsFiscal = request.Request.IsFiscal;
        order.PaidAmount = paymentMethod == PaymentMethod.Credit ? 0 : request.Request.PaidAmount;
        order.ChangeAmount = paymentMethod == PaymentMethod.Credit ? 0 : request.Request.PaidAmount - totalAmount;
        order.Status = OrderStatus.Paid;
        if (paymentMethod == PaymentMethod.Credit)
        {
            order.Counterparty!.CurrentDebtAmount += totalAmount;
            await _counterpartyRepository.AddDebtEntryAsync(new Domain.Entities.CounterpartyDebtEntry
            {
                CompanyId = order.CompanyId,
                CounterpartyId = order.Counterparty.Id,
                Type = CounterpartyDebtEntryType.CreditSale,
                Amount = totalAmount,
                BalanceAfter = order.Counterparty.CurrentDebtAmount,
                OrderId = order.Id,
                CreatedByUserId = _currentUserService.UserId > 0 ? _currentUserService.UserId : null
            }, cancellationToken);
        }
        order.ReceiptNumber = $"RCPT-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{order.Id}";
        order.ClosedAt = order.PaidAt;
        if (order.Table is not null)
            order.Table.IsOccupied = false;

        _orderRepository.Update(order);
        await _orderRepository.SaveChangesAsync(cancellationToken);

        return BuildResponse(order);
    }

    private static OrderResponse BuildResponse(Domain.Entities.Order order)
    {
        return new OrderResponse
        {
            Id = order.Id,
            CompanyId = order.CompanyId,
            OrderNumber = order.OrderNumber,
            RestaurantId = order.RestaurantId,
            RestaurantName = order.Restaurant?.Name,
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
            TotalAmount = order.TotalAmount,
            DiscountCode = order.DiscountCode,
            DiscountAmount = order.DiscountAmount,
            ServiceChargePercent = order.ServiceChargePercent,
            ServiceChargeAmount = order.ServiceChargeAmount,
            IsPaid = order.IsPaid,
            PaidAt = order.PaidAt,
            PaymentMethod = order.PaymentMethod?.ToString(),
            PaidAmount = order.PaidAmount,
            ChangeAmount = order.ChangeAmount,
            ReceiptNumber = order.ReceiptNumber,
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
                MenuItemType = x.MenuItem.PreparationType.ToString(),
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
                PreparationType = x.PreparationType,
                Status = x.Status.ToString(),
                Note = x.Note
            }).ToList()
        };
    }
}
