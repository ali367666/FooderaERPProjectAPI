using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreReturnLineResponse
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    public StoreReturnCondition Condition { get; set; }
}
