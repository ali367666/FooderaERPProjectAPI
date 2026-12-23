namespace Application.Orders.Dtos;

public class OrderResponse
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public string OrderNumber { get; set; } = default!;
    public int RestaurantId { get; set; }
    public string? RestaurantName { get; set; }
    public int TableId { get; set; }
    public string? TableName { get; set; }
    public int WaiterId { get; set; }
    public string? WaiterName { get; set; }
    public int? ProcessedByUserId { get; set; }
    public string? ProcessedByUserName { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string Status { get; set; } = default!;
    public string? Note { get; set; }
    public int? GuestCount { get; set; }
    public int? CounterpartyId { get; set; }
    public string? CounterpartyName { get; set; }
    public decimal? CounterpartyDebtAmount { get; set; }
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public string? DiscountCode { get; set; }
    public decimal DiscountAmount { get; set; }
    /// <summary>The service charge in manat. On an open order it comes on top of <c>TotalAmount</c>; a paid order's total already holds it.</summary>
    public decimal? ServiceChargeAmount { get; set; }
    /// <summary>The percentage the charge follows; null when it was typed as a sum (or there is none).</summary>
    public decimal? ServiceChargePercent { get; set; }
    /// <summary>What the customer pays in all: the total with the service charge and the table rental.</summary>
    public decimal GrandTotal => Application.Common.Helpers.OrderTotals.GrandTotal(
        IsPaid || Status == nameof(Domain.Enums.OrderStatus.Paid), TotalAmount, ServiceChargeAmount, TableRentalAmount);
    public bool IsPaid { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? PaymentMethod { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public string? ReceiptNumber { get; set; }

    public decimal? TableHourlyRate { get; set; }
    public DateTime? TableRentalStartedAt { get; set; }
    public DateTime? TableRentalStoppedAt { get; set; }
    public DateTime? TableRentalPausedAt { get; set; }
    public decimal? TableRentalAmount { get; set; }

    public DateTime? HoldUntilUtc { get; set; }
    public DateTime? BillPrintedAt { get; set; }
    public bool IsBillLocked { get; set; }

    public bool IsDelivery { get; set; }

    /// <summary>Banquet order: banquet-menu products only, at banquet prices, prices locked.</summary>
    public bool IsBanquet { get; set; }

    /// <summary>The tables of a banquet order (empty for ordinary orders); <c>TableId</c> is the first of them.</summary>
    public List<Application.Banquets.Dtos.BanquetTableRef> BanquetTables { get; set; } = new();
    public string? DeliveryAddress { get; set; }
    public string? DeliveryPhone { get; set; }
    public int? DeliveryDriverEmployeeId { get; set; }
    public string? DeliveryDriverName { get; set; }

    public List<OrderLineResponse> Lines { get; set; } = new();
}