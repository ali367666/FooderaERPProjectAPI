using Application.StockPurchase;
using Domain.Enums;

namespace Application.BackOffice;

public static class StockPurchaseCardsBuilder
{
    /// <summary>The same figures the purchase list shows, added up over the given purchases.</summary>
    public static StockPurchaseCards Build(IEnumerable<Domain.Entities.WarehouseAndStock.StockPurchase> purchases)
    {
        var rows = purchases
            .Select(p => (p.Status, Figures: StockPurchaseMapper.ToResponse(p, new Dictionary<int, string>())))
            .ToList();
        var completed = rows.Where(r => r.Status == StockPurchaseStatus.Completed).Select(r => r.Figures).ToList();
        var undecided = rows.Count(r =>
            r.Status is StockPurchaseStatus.Draft or StockPurchaseStatus.Pending or StockPurchaseStatus.Approved);

        return new StockPurchaseCards(
            completed.Sum(r => r.NetTotalAzn),
            completed.Sum(r => r.PaidAmountAzn),
            completed.Sum(r => r.RemainingAzn),
            undecided + completed.Count(r => r.RemainingAzn > 0));
    }
}
