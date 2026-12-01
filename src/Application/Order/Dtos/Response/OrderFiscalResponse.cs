namespace Application.Orders.Dtos.Response;

public class OrderFiscalResponse
{
    /// <summary>A <c>StoreFiscalStatus</c> value.</summary>
    public int Status { get; set; }
    public string? ReceiptNo { get; set; }
    public string? Error { get; set; }
}
