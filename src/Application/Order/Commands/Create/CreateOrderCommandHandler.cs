using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Orders.Dtos;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Orders.Commands.Create;

public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, OrderResponse>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IRestaurantTableRepository _restaurantTableRepository;
    private readonly IEmployeeRepository _employeeRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ICompanySettingsRepository _companySettingsRepository;
    private readonly ILogger<CreateOrderCommandHandler> _logger;

    public CreateOrderCommandHandler(
        IOrderRepository orderRepository,
        IRestaurantTableRepository restaurantTableRepository,
        IEmployeeRepository employeeRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ICompanySettingsRepository companySettingsRepository,
        ILogger<CreateOrderCommandHandler> logger)
    {
        _orderRepository = orderRepository;
        _restaurantTableRepository = restaurantTableRepository;
        _employeeRepository = employeeRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _companySettingsRepository = companySettingsRepository;
        _logger = logger;
    }

    public async Task<OrderResponse> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        _logger.LogInformation(
            "CreateOrderCommand başladı. RestaurantId: {RestaurantId}, TableId: {TableId}, WaiterId: {WaiterId}, CompanyId: {CompanyId}",
            request.Request.RestaurantId,
            request.Request.TableId,
            request.Request.WaiterId,
            companyId);

        var waiter = await _employeeRepository.GetByIdAsync(
            request.Request.WaiterId,
            companyId,
            cancellationToken);

        if (waiter is null || !_currentUserService.CanAccessCompany(waiter.CompanyId))
        {
            _logger.LogWarning(
                "Order yaradılmadı. Garson tapılmadı. WaiterId: {WaiterId}, CompanyId: {CompanyId}",
                request.Request.WaiterId,
                companyId);

            throw new NotFoundException("Garson tapılmadı.");
        }

        var orderNumber = await GenerateOrderNumberAsync(companyId, cancellationToken);

        Domain.Entities.RestaurantTable table;
        if (request.Request.IsDelivery || request.Request.IsTakeAway)
        {
            // Every delivery / take-away order gets its own dedicated virtual "table" — the schema
            // requires a TableId, and reusing one shared table (like store-mode's virtual sale
            // table) would block concurrent orders via HasOpenOrderForTableAsync below.
            var isTakeAway = !request.Request.IsDelivery;
            table = new Domain.Entities.RestaurantTable
            {
                CompanyId = companyId,
                RestaurantId = request.Request.RestaurantId,
                Name = isTakeAway ? $"Tez satış #{orderNumber}" : $"Çatdırılma #{orderNumber}",
                Capacity = 1,
                IsActive = true,
                IsOccupied = false,
                Type = isTakeAway ? RestaurantTableType.TakeAway : RestaurantTableType.Delivery
            };
            await _restaurantTableRepository.AddAsync(table, cancellationToken);
            await _restaurantTableRepository.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var existingTable = await _restaurantTableRepository.GetByIdAsync(
                request.Request.TableId ?? 0,
                companyId,
                cancellationToken);

            if (existingTable is null)
            {
                _logger.LogWarning(
                    "Order yaradılmadı. Masa tapılmadı. TableId: {TableId}, CompanyId: {CompanyId}",
                    request.Request.TableId,
                    companyId);

                throw new NotFoundException("Masa tapılmadı.");
            }

            var hasOpenOrder = await _orderRepository.HasOpenOrderForTableAsync(
                existingTable.Id,
                companyId,
                cancellationToken);

            if (hasOpenOrder)
            {
                _logger.LogWarning(
                    "Order yaradılmadı. Masa üçün artıq açıq sifariş var. TableId: {TableId}, CompanyId: {CompanyId}",
                    request.Request.TableId,
                    companyId);

                throw new BadRequestException("Bu masa üçün artıq açıq sifariş mövcuddur.");
            }

            table = existingTable;
        }

        // The company's service charge is for being served at a table: deliveries and take-aways go without it. The order keeps
        // the percentage it was opened with, so changing the setting never moves a bill that is already open.
        var isServedAtTable = table.Type is not (RestaurantTableType.Delivery or RestaurantTableType.TakeAway);
        var servicePercent = isServedAtTable
            ? (await _companySettingsRepository.GetByCompanyIdAsync(companyId, cancellationToken))?.ServiceChargePercent
            : null;

        var order = new Domain.Entities.Order
        {
            CompanyId = companyId,
            OrderNumber = orderNumber,
            RestaurantId = request.Request.RestaurantId,
            TableId = table.Id,
            WaiterId = request.Request.WaiterId,
            Status = OrderStatus.Draft,
            Note = string.IsNullOrWhiteSpace(request.Request.Note)
                ? null
                : request.Request.Note.Trim(),
            GuestCount = request.Request.GuestCount,
            OpenedAt = DateTime.UtcNow,
            TotalAmount = 0,
            ServiceChargePercent = servicePercent is > 0 ? servicePercent : null,
            IsDelivery = request.Request.IsDelivery,
            // A banquet hall's tables always sell the banquet menu.
            IsBanquet = request.Request.IsBanquet || table.Section?.IsBanquet == true,
            DeliveryAddress = request.Request.IsDelivery && !string.IsNullOrWhiteSpace(request.Request.DeliveryAddress)
                ? request.Request.DeliveryAddress.Trim()
                : null,
            DeliveryPhone = request.Request.IsDelivery && !string.IsNullOrWhiteSpace(request.Request.DeliveryPhone)
                ? request.Request.DeliveryPhone.Trim()
                : null
        };

        await _orderRepository.AddAsync(order, cancellationToken);
        await _orderRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "Order",
                    EntityId = order.Id.ToString(),
                    ActionType = "Create",
                    Message = $"Sifariş yaradıldı. Id: {order.Id}, Sifariş nömrəsi: {order.OrderNumber}, Filial: {order.RestaurantId}, Masa: {order.TableId}, Ofisiant: {order.WaiterId}, Status: {AzerbaijaniNames.Value(order.Status)}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "Order üçün audit log yazıldı. OrderId: {OrderId}",
                order.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "Order create audit log yazılarkən xəta baş verdi. OrderId: {OrderId}",
                order.Id);
        }

        _logger.LogInformation(
            "Order uğurla yaradıldı. OrderId: {OrderId}, OrderNumber: {OrderNumber}, CompanyId: {CompanyId}",
            order.Id,
            order.OrderNumber,
            companyId);

        return new OrderResponse
        {
            Id = order.Id,
            CompanyId = order.CompanyId,
            OrderNumber = order.OrderNumber,
            RestaurantId = order.RestaurantId,
            RestaurantName = table.Restaurant?.Name,
            TableId = order.TableId,
            TableName = table.Name,
            WaiterId = order.WaiterId,
            WaiterName = $"{waiter.FirstName} {waiter.LastName}",
            ProcessedByUserId = order.ProcessedByUserId,
            ProcessedByUserName = null,
            ProcessedAt = order.ProcessedAt,
            Status = order.Status.ToString(),
            Note = order.Note,
            GuestCount = order.GuestCount,
            CounterpartyId = order.CounterpartyId,
            CounterpartyName = order.Counterparty?.Name,
            CounterpartyDebtAmount = order.Counterparty?.CurrentDebtAmount,
            OpenedAt = order.OpenedAt,
            ClosedAt = order.ClosedAt,
            TotalAmount = 0,
            ServiceChargePercent = order.ServiceChargePercent,
            TableHourlyRate = table.HourlyRate,
            Lines = new List<OrderLineResponse>()
        };
    }

    private async Task<string> GenerateOrderNumberAsync(int companyId, CancellationToken cancellationToken)
    {
        string orderNumber;

        do
        {
            orderNumber = $"ORD-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        }
        while (await _orderRepository.ExistsByOrderNumberAsync(orderNumber, companyId, cancellationToken));

        return orderNumber;
    }
}