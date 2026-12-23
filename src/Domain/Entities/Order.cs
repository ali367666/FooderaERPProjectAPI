using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;
public class Order : CompanyEntity<int>
{
    public string OrderNumber { get; set; } = default!;

    public int RestaurantId { get; set; }   // ✅ əlavə et
    public Restaurant Restaurant { get; set; } = default!;

    public int TableId { get; set; }
    public RestaurantTable Table { get; set; } = default!;

    public int WaiterId { get; set; }
    public Employee Waiter { get; set; } = default!;
    public int? ProcessedByUserId { get; set; }
    public User? ProcessedByUser { get; set; }
    public DateTime? ProcessedAt { get; set; }

    public OrderStatus Status { get; set; } = OrderStatus.Open;

    public string? Note { get; set; }
    public int? GuestCount { get; set; }
    public int? CounterpartyId { get; set; }
    public Counterparty? Counterparty { get; set; }
    public decimal TotalAmount { get; set; }
    public bool IsPaid { get; set; }
    public DateTime? PaidAt { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }

    /// <summary>
    /// A banquet order: only banquet-menu products can be added, each at its banquet price, and line
    /// prices can't be changed on the order screen.
    /// </summary>
    public bool IsBanquet { get; set; }

    /// <summary>The tables of a banquet order (one bill for all of them); empty for ordinary orders.</summary>
    public ICollection<OrderTable> BanquetTables { get; set; } = new List<OrderTable>();

    /// <summary>The bank of a card payment settled in one go (parts record theirs on OrderPayment).</summary>
    public int? BankCounterpartyId { get; set; }
    public Counterparty? BankCounterparty { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public string? ReceiptNumber { get; set; }

    /// <summary>
    /// Rung through the fiscal (tax) register — the lamp on the POS screen was on. Such a sale shows its
    /// VAT on the receipt; one rung through the ordinary register does not.
    /// </summary>
    public bool IsFiscal { get; set; }
    /// <summary>What the fiscal register answered.</summary>
    public StoreFiscalStatus FiscalStatus { get; set; } = StoreFiscalStatus.NotRequired;
    public string? FiscalReceiptNo { get; set; }
    public string? FiscalError { get; set; }

    public int? DiscountId { get; set; }
    public Discount? Discount { get; set; }
    public string? DiscountCode { get; set; }
    public decimal DiscountAmount { get; set; } = 0;
    public decimal? ServiceChargeAmount { get; set; }
    /// <summary>The percentage <see cref="ServiceChargeAmount"/> follows as the bill changes; null when it was typed as a sum (or there is none).</summary>
    public decimal? ServiceChargePercent { get; set; }

    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    /// <summary>
    /// When set, the whole order is "parked" — its lines are hidden from the kitchen queue and
    /// excluded from kitchen ticket printing until released, regardless of any per-line hold.
    /// </summary>
    public DateTime? HoldUntilUtc { get; set; }

    /// <summary>When the customer bill ("Hesab") was last printed before payment.</summary>
    public DateTime? BillPrintedAt { get; set; }

    /// <summary>Set when the bill is printed while LockOrderAfterBill is on — the order can no longer
    /// be changed until someone with Pos.UnlockBill unlocks it.</summary>
    public bool IsBillLocked { get; set; }

    /// <summary>
    /// The restaurant's own courier delivery (as opposed to a third-party integration like
    /// Wolt/Bolt/189) — priced from each item's Package price instead of the usual station price.
    /// </summary>
    public bool IsDelivery { get; set; }
    public string? DeliveryAddress { get; set; }
    public string? DeliveryPhone { get; set; }
    public int? DeliveryDriverEmployeeId { get; set; }
    public Employee? DeliveryDriverEmployee { get; set; }

    public DateTime? TableRentalStartedAt { get; set; }
    public DateTime? TableRentalStoppedAt { get; set; }
    /// <summary>When the timer was paused (null = running or never started). While paused the time is not counted; resuming moves <see cref="TableRentalStartedAt"/> forward by the pause.</summary>
    public DateTime? TableRentalPausedAt { get; set; }
    public decimal? TableRentalAmount { get; set; }

    public ICollection<OrderLine> Lines { get; set; } = new List<OrderLine>();
}