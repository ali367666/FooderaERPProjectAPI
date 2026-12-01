namespace Application.StoreMode.Cash.Dtos.Response;

// ---- DTOs ----------------------------------------------------------------------------------

public class StoreExpenseItemResponse
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public bool IsActive { get; set; }
}
