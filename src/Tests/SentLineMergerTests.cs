using Application.Orders.Services;
using Domain.Entities;
using Domain.Enums;
using Xunit;

namespace Tests;

public class SentLineMergerTests
{
    private static readonly MenuItem Set = new() { Id = 1, Name = "Set", IsSet = true };
    private static readonly MenuItem Cola = new() { Id = 2, Name = "Cola", PrinterId = 1 };
    private static readonly MenuItem Fanta = new() { Id = 3, Name = "Fanta", PrinterId = 1 };

    private readonly Order _order = new() { Id = 1 };
    private int _id;

    private OrderLine Add(MenuItem item, int quantity, OrderLine? parent = null, bool printed = true)
    {
        var line = new OrderLine
        {
            Id = ++_id, OrderId = 1, MenuItemId = item.Id, MenuItem = item, Quantity = quantity, UnitPrice = parent is null ? 10m : 0m,
            ParentLineId = parent?.Id, KitchenPrintedAt = printed ? DateTime.UtcNow : null
        };
        _order.Lines.Add(line);
        return line;
    }

    private List<OrderLine> Merge() => SentLineMerger.Merge(_order, new HashSet<int>());

    [Fact]
    public void Sets_with_the_same_picks_become_one_with_the_picks_added_up()
    {
        var first = Add(Set, 2, printed: false);
        var firstCola = Add(Cola, 2, first);
        var second = Add(Set, 1, printed: false);
        var secondCola = Add(Cola, 1, second);

        var gone = Merge();

        Assert.Equal(new[] { secondCola, second }, gone);
        Assert.Equal((3, 30m, 3), (first.Quantity, first.LineTotal, firstCola.Quantity));
        Assert.Equal(2, _order.Lines.Count);
    }

    [Fact]
    public void Sets_with_other_picks_stay_apart()
    {
        Add(Cola, 1, Add(Set, 1, printed: false));
        Add(Fanta, 1, Add(Set, 1, printed: false));

        Assert.Empty(Merge());
    }

    [Fact]
    public void A_set_still_waiting_for_one_of_its_printers_is_left_alone()
    {
        Add(Cola, 1, Add(Set, 1, printed: false));
        Add(Cola, 1, Add(Set, 1, printed: false), printed: false);

        Assert.Empty(Merge());
    }
}
