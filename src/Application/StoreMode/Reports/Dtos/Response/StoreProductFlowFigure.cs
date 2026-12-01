namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProductFlowFigure
{
    /// <summary>Signed: plus grew the stock, minus took it down.</summary>
    public decimal Qty { get; set; }
    public decimal Value { get; set; }
}
