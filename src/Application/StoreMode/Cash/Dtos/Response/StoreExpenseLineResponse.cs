namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreExpenseLineResponse
{
    public int Id { get; set; }
    public int RegisterId { get; set; }
    public string RegisterName { get; set; } = default!;
    public int ExpenseItemId { get; set; }
    public string ExpenseItemName { get; set; } = default!;
    public string? Payee { get; set; }
    public decimal Amount { get; set; }
    public string? Note { get; set; }
}
