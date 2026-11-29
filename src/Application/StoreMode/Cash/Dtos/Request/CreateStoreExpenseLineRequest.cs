namespace Application.StoreMode.Cash.Dtos.Request;

public class CreateStoreExpenseLineRequest
{
    public int RegisterId { get; set; }
    public int ExpenseItemId { get; set; }

    /// <summary>To whom the money is paid (kimə).</summary>
    public string? Payee { get; set; }
    public decimal Amount { get; set; }
    public string? Note { get; set; }
}
