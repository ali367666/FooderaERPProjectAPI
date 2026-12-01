namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreProfitLossResponse
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    public int SalesCount { get; set; }

    /// <summary>Net sales less returns: the turnover (satış dövriyyəsi).</summary>
    public decimal Sales { get; set; }

    /// <summary>What the goods sold cost, returned goods given back (satılan malların maya dəyəri).</summary>
    public decimal CostOfGoods { get; set; }

    /// <summary>Sales less the cost of goods (ümumi mənfəət).</summary>
    public decimal GrossProfit { get; set; }

    /// <summary>Other expenses paid out of the tills in the period (digər xərclər), cancelled documents left out.</summary>
    public decimal Expenses { get; set; }

    /// <summary>Gross profit less expenses (təmiz gəlir); negative is a loss.</summary>
    public decimal NetIncome { get; set; }

    public List<StoreProfitLossExpenseResponse> ExpensesByItem { get; set; } = new();
    public List<StoreProfitLossDayResponse> Days { get; set; } = new();
}
