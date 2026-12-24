using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class OrderLine : CompanyEntity<int>
{
    public int OrderId { get; set; }
    public Order Order { get; set; } = default!;

    public int MenuItemId { get; set; }
    public MenuItem MenuItem { get; set; } = default!;

    /// <summary>The size chosen for a product sold in sizes; the name and factor are kept as they were when it was sold.</summary>
    public int? MenuItemVariantId { get; set; }
    public string? VariantName { get; set; }
    /// <summary>How many times the recipe this line uses (the size's factor when it was sold).</summary>
    public decimal VariantFactor { get; set; } = 1m;

    /// <summary>The product's name, with the size when there is one: "Margarita (30 sm)".</summary>
    public string DisplayName => string.IsNullOrEmpty(VariantName) ? MenuItem.Name : $"{MenuItem.Name} ({VariantName})";

    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public PreparationType PreparationType { get; set; }
    public string? Note { get; set; }

    /// <summary>Complimentary item — printed/shown, but contributes 0 to the order total.</summary>
    public bool IsGift { get; set; }
    /// <summary>Who marked the line as a gift, and when — for the gifts report.</summary>
    public int? GiftedByUserId { get; set; }
    public DateTime? GiftedAtUtc { get; set; }

    /// <summary>Manual per-line discount (AZN) applied to this line only.</summary>
    public decimal DiscountAmount { get; set; }
    public bool IsStockDeducted { get; set; }
    public DateTime? HoldUntilUtc { get; set; }
    public DateTime? KitchenPrintedAt { get; set; }
    /// <summary>When the order was confirmed with this line on it; from then on changing or removing it needs its own permission.</summary>
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? TimeBasedStartedAt { get; set; }
    public DateTime? TimeBasedStoppedAt { get; set; }

    public OrderLineStatus Status { get; set; } = OrderLineStatus.Pending;

    /// <summary>How much of Quantity has been given back via SaleReturn (same unit as Quantity).</summary>
    public int ReturnedQuantity { get; set; }

    public int? ParentLineId { get; set; }
    public OrderLine? ParentLine { get; set; }

    /// <summary>When the kitchen started preparing the line.</summary>
    public DateTime? KitchenStartedAtUtc { get; set; }
    /// <summary>When the kitchen marked the line ready.</summary>
    public DateTime? KitchenReadyAtUtc { get; set; }
}