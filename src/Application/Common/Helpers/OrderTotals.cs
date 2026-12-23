namespace Application.Common.Helpers;

/// <summary>
/// The totals of an order that is not paid yet, worked out in one place for every handler that changes the bill:
/// <c>TotalAmount</c> is the lines after the order discount, and a percentage service charge follows it. The amount is always
/// set from the current total, never added to, so recalculating any number of times gives the same bill.
/// </summary>
public static class OrderTotals
{
    /// <summary>The service charge on a bill of <paramref name="net"/> (lines − discount; the table rental is not charged for).</summary>
    public static decimal ServiceCharge(decimal net, decimal percent) =>
        Math.Round(Math.Max(0, net) * percent / 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>Sets the total (lines − discount) and brings the service charge in step. Returns true when either changed.</summary>
    public static bool Apply(Domain.Entities.Order order, decimal subtotal)
    {
        var (total, service) = (order.TotalAmount, order.ServiceChargeAmount);
        order.TotalAmount = Math.Max(0, subtotal - order.DiscountAmount);
        RefreshServiceCharge(order, order.TotalAmount);
        return order.TotalAmount != total || order.ServiceChargeAmount != service;
    }

    /// <summary>A percentage charge follows the bill; a sum typed by hand (no percentage on the order) stays as it is.</summary>
    public static void RefreshServiceCharge(Domain.Entities.Order order, decimal net)
    {
        if (order.ServiceChargePercent is not { } percent)
            return;
        var amount = ServiceCharge(net, percent);
        order.ServiceChargeAmount = amount > 0 ? amount : null;
    }

    /// <summary>
    /// What the customer pays in all. A paid order's <c>TotalAmount</c> already holds the service charge and the table rental;
    /// on an open one they come on top.
    /// </summary>
    public static decimal GrandTotal(bool isPaid, decimal totalAmount, decimal? serviceCharge, decimal? tableRental) =>
        isPaid ? totalAmount : totalAmount + (serviceCharge ?? 0) + (tableRental ?? 0);
}
