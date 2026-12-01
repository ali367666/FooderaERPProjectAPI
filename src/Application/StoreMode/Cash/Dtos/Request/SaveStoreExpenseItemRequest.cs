namespace Application.StoreMode.Cash.Dtos.Request;

public class SaveStoreExpenseItemRequest
{
    public string Name { get; set; } = default!;
    public bool IsActive { get; set; } = true;
}
