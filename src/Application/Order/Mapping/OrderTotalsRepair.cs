using Application.Common.Helpers;
using Domain.Enums;

namespace Application.Orders.Mapping;

/// <summary>
/// Brings the totals of older orders in line with their lines (a line total or an unpaid order total saved by an earlier version
/// can differ from what the lines add up to). Returns true when something was changed and needs saving.
/// </summary>
public static class OrderTotalsRepair
{
    public static bool Apply(IEnumerable<Domain.Entities.Order> orders)
    {
        var changed = false;
        foreach (var order in orders)
        {
            foreach (var line in order.Lines)
            {
                var expectedLineTotal = OrderLinePricing.ComputeLineTotal(line);
                if (line.LineTotal != expectedLineTotal)
                {
                    line.LineTotal = expectedLineTotal;
                    changed = true;
                }
            }

            var subtotal = order.Lines
                .DistinctBy(x => x.Id)
                .Where(x => x.Status != OrderLineStatus.Cancelled)
                .Sum(x => x.LineTotal);
            if (!order.IsPaid && OrderTotals.Apply(order, subtotal))
                changed = true;
        }

        return changed;
    }
}
