namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreSalesReportResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    public int SalesCount { get; set; }
    public decimal GrossSales { get; set; }
    public decimal Discounts { get; set; }
    public decimal NetSales { get; set; }
    public decimal Vat { get; set; }
    public decimal CostOfGoods { get; set; }
    public decimal AverageReceipt { get; set; }

    public int CancelledCount { get; set; }
    public decimal CancelledTotal { get; set; }
    public int ReturnsCount { get; set; }
    public decimal ReturnsTotal { get; set; }
    public decimal ReturnedCost { get; set; }

    /// <summary>Net sales less returns.</summary>
    public decimal NetAfterReturns { get; set; }

    /// <summary>Net after returns less the cost of what was sold (returned sellable goods give their cost back).</summary>
    public decimal Profit { get; set; }

    public List<StoreReportRow> ByDay { get; set; } = new();
    public List<StoreReportRow> ByProduct { get; set; } = new();
    public List<StoreReportRow> ByCategory { get; set; } = new();
    public List<StoreReportRow> ByCashier { get; set; } = new();
    public List<StoreReportRow> ByRegister { get; set; } = new();
    public List<StoreReportRow> ByPayment { get; set; } = new();

    /// <summary>Active products with no sale in the period.</summary>
    public List<StoreUnsoldProduct> Unsold { get; set; } = new();
}
