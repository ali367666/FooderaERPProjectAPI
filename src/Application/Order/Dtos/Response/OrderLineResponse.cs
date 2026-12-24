using Domain.Enums;

namespace Application.Orders.Dtos;

public class OrderLineResponse
{
    public int Id { get; set; }
    public int MenuItemId { get; set; }
    public string MenuItemName { get; set; } = default!;
    public string MenuItemType { get; set; } = default!;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public DateTime? HoldUntilUtc { get; set; }
    public DateTime? KitchenPrintedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? TimeBasedStartedAt { get; set; }
    public DateTime? TimeBasedStoppedAt { get; set; }
    public bool IsTimeBased { get; set; }
    public bool IsWeightBased { get; set; }
    public bool IsGift { get; set; }
    /// <summary>When the line was rung up — shown per item on the sales receipt view.</summary>
    public DateTime? CreatedAtUtc { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? Note { get; set; }
    public PreparationType PreparationType { get; set; }
    public string Status { get; set; } = default!;
    public int? ParentLineId { get; set; }
}