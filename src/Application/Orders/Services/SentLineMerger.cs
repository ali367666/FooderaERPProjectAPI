using Application.Common.Helpers;
using Domain.Entities;
using Domain.Enums;

namespace Application.Orders.Services;

/// <summary>
/// A repeat of something already ordered stays on its own line until the kitchen has it; after that the bill needs only
/// one line with the total. Only lines that are alike in every way that matters are joined, sets only with the same picks.
/// </summary>
public static class SentLineMerger
{
    /// <summary>
    /// Joins the sent lines of <paramref name="order"/> into the oldest alike one and takes the others off the order.
    /// Returns the lines to delete, a set's picks before the set. A line somebody already paid for is never removed.
    /// </summary>
    public static List<OrderLine> Merge(Domain.Entities.Order order, IReadOnlySet<int> paidLineIds)
    {
        var removed = new List<OrderLine>();
        if (order.Status is OrderStatus.Paid or OrderStatus.Cancelled)
            return removed;

        var lines = order.Lines.Distinct().Where(x => x.Status != OrderLineStatus.Cancelled).ToList();
        var picks = lines.Where(x => x.ParentLineId != null).ToLookup(x => x.ParentLineId!.Value);
        var now = DateTime.UtcNow;
        var kept = new List<OrderLine>();

        foreach (var line in lines.Where(x => x.ParentLineId == null).OrderBy(x => x.Id))
        {
            var own = picks[line.Id].ToList();
            if (!CanJoin(line, own, now))
                continue;

            var target = kept.FirstOrDefault(x => Alike(x, picks[x.Id].ToList(), line, own));
            if (target is null || own.Prepend(line).Any(x => paidLineIds.Contains(x.Id)))
            {
                kept.Add(line);
                continue;
            }

            foreach (var group in own.GroupBy(x => x.MenuItemId))
            {
                var into = picks[target.Id].First(x => x.MenuItemId == group.Key);
                into.Quantity += group.Sum(x => x.Quantity);
            }
            target.Quantity += line.Quantity;
            target.DiscountAmount += line.DiscountAmount;
            target.LineTotal = OrderLinePricing.ComputeLineTotal(target);

            removed.AddRange(own);
            removed.Add(line);
        }

        foreach (var line in removed)
            order.Lines.Remove(line);

        return removed;
    }

    /// <summary>Sent, with nothing of it still waiting for a printer, and a plain count of portions.</summary>
    private static bool CanJoin(OrderLine line, List<OrderLine> picks, DateTime now)
    {
        var all = picks.Prepend(line).ToList();
        return all.Any(x => x.KitchenPrintedAt != null)
            && !all.Any(x => x.KitchenPrintedAt == null && PrinterOf(x) != null)
            && !(line.HoldUntilUtc > now)
            && line.ReturnedQuantity == 0
            && !line.MenuItem.IsTimeBased
            && !OrderLinePricing.IsWeightBased(line.MenuItem.UnitId);
    }

    private static int? PrinterOf(OrderLine line) =>
        line.MenuItem.IsSet ? line.MenuItem.SetPrinterId ?? line.MenuItem.PrinterId : line.MenuItem.PrinterId;

    private static bool Alike(OrderLine a, List<OrderLine> aPicks, OrderLine b, List<OrderLine> bPicks)
    {
        if (a.MenuItemId != b.MenuItemId || a.UnitPrice != b.UnitPrice || a.Note != b.Note
            || a.IsGift != b.IsGift || a.GiftedByUserId != b.GiftedByUserId
            || a.Status != b.Status || a.IsStockDeducted != b.IsStockDeducted)
            return false;

        // The same picks per portion: 2 sets with 2 colas are alike with 1 set with 1 cola.
        var mine = aPicks.GroupBy(x => x.MenuItemId).ToDictionary(g => g.Key, g => g.ToList());
        var theirs = bPicks.GroupBy(x => x.MenuItemId).ToDictionary(g => g.Key, g => g.ToList());
        return mine.Count == theirs.Count && mine.All(m =>
            theirs.TryGetValue(m.Key, out var other)
            && m.Value.Sum(x => x.Quantity) * b.Quantity == other.Sum(x => x.Quantity) * a.Quantity
            && m.Value[0].Status == other[0].Status
            && m.Value[0].Note == other[0].Note);
    }
}
