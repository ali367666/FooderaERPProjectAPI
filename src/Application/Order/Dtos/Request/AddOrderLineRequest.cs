namespace Application.Orders.Dtos;

public class AddOrderLineRequest
{
    public int OrderId { get; set; }
    public int MenuItemId { get; set; }

    /// <summary>The size, for a product sold in sizes (required then; ignored for any other).</summary>
    public int? MenuItemVariantId { get; set; }
    public int Quantity { get; set; }
    public string? Note { get; set; }
    public int? HoldMinutes { get; set; }
}