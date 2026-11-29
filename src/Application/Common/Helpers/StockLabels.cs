using Domain.Enums;

namespace Application.Common.Helpers;

public static class StockLabels
{
    public static string Unit(UnitOfMeasure unit) => unit switch
    {
        UnitOfMeasure.Piece => "ədəd",
        UnitOfMeasure.Kg => "kq",
        UnitOfMeasure.Gram => "q",
        UnitOfMeasure.Liter => "litr",
        UnitOfMeasure.Ml => "ml",
        _ => unit.ToString()
    };

    /// <summary>
    /// Judged on the item's stock in all warehouses against its minimum: Critical below the minimum, Low below one and a half
    /// minimums, otherwise Enough (an item without a minimum is always Enough).
    /// </summary>
    public static string Level(decimal totalQuantity, decimal minimumStock)
        => minimumStock <= 0 ? "Enough"
            : totalQuantity < minimumStock ? "Critical"
            : totalQuantity < minimumStock * 1.5m ? "Low"
            : "Enough";
}
