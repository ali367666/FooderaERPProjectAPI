namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreUnsoldProduct
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public string? CategoryName { get; set; }
    public decimal Stock { get; set; }
}
