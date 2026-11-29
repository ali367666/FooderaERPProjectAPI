namespace Application.StoreMode.Cash.Dtos.Request;

public class CreateStoreExpenseRequest
{
    public string? Note { get; set; }
    public List<CreateStoreExpenseLineRequest> Lines { get; set; } = new();
}
