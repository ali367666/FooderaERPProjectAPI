using Application.Orders.Dtos;

namespace Application.Orders.Mapping;

/// <summary>An order with its table, waiter, lines and so on as the response the screens read; the plain list and the paged list share it.</summary>
public static class OrderResponseMapper
{
    public static OrderResponse ToResponse(Domain.Entities.Order order) => new()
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
        ServiceChargeAmount = order.ServiceChargeAmount,
        ServiceChargePercent = order.ServiceChargePercent,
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
        BanquetTables = order.BanquetTables
            .Select(b => new Application.Banquets.Dtos.BanquetTableRef
            {
                Id = b.TableId,
                Name = b.Table?.Name ?? string.Empty,
                Capacity = b.Table?.Capacity ?? 0,
                SectionId = b.Table?.SectionId
            })
            .ToList(),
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
            CreatedAtUtc = x.CreatedAtUtc,
            DiscountAmount = x.DiscountAmount,
            PreparationType = x.PreparationType,
            Note = x.Note,
            Status = x.Status.ToString()
        }).ToList()
    };
}
