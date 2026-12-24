using Domain.Entities;

namespace Application.Common.Helpers;

public static class OrderLineConfirmation
{
    /// <summary>The line, or a part of it when it is a set, was confirmed or already sent to the kitchen.</summary>
    public static bool IsConfirmed(Domain.Entities.Order order, OrderLine line) =>
        Sent(line) || order.Lines.Any(x => x.ParentLineId == line.Id && Sent(x));

    private static bool Sent(OrderLine line) => line.ConfirmedAt is not null || line.KitchenPrintedAt is not null;
}
