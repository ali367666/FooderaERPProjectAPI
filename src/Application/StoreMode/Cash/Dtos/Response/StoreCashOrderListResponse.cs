namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreCashOrderListResponse
{
    /// <summary>Money taken in and paid out by the orders shown (cancelled ones left out).</summary>
    public decimal TotalIn { get; set; }
    public decimal TotalOut { get; set; }
    public List<StoreCashOrderResponse> Items { get; set; } = new();
}
