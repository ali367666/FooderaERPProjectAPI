using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Order.Dtos.Request;
using Application.OrderLines.Commands.Update;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class UpdateOrderLineTests
{
    private readonly IOrderLineRepository _lines = Substitute.For<IOrderLineRepository>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IRecipeStockDeductionService _stock = Substitute.For<IRecipeStockDeductionService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IMenuItemSetComponentRepository _components = Substitute.For<IMenuItemSetComponentRepository>();
    private readonly IMenuItemRepository _items = Substitute.For<IMenuItemRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IDiscountRepository _discounts = Substitute.For<IDiscountRepository>();
    private readonly IOrderCancellationRepository _cancellations = Substitute.For<IOrderCancellationRepository>();
    private readonly MenuItem _menu = new() { Id = 100, Name = "Plov", Price = 10, UnitId = 1 };
    private readonly OrderLine _line;
    private readonly OrderLine _other;
    private readonly Order _order;

    public UpdateOrderLineTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        Allow(Domain.Constants.AppPermissions.PosEditProductInSale);
        _line = new OrderLine { Id = 1, OrderId = 10, MenuItemId = 100, MenuItem = _menu, Quantity = 2, UnitPrice = 10, LineTotal = 20, Status = OrderLineStatus.Pending };
        _other = new OrderLine { Id = 2, OrderId = 10, MenuItemId = 101, MenuItem = new MenuItem { Id = 101, Name = "Tea" }, Quantity = 1, UnitPrice = 5, LineTotal = 5, Status = OrderLineStatus.Pending };
        _order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Open, TotalAmount = 25 };
        _order.Lines.Add(_line);
        _order.Lines.Add(_other);
        _lines.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(_line);
        _orders.GetByIdAsync(10, 1, Arg.Any<CancellationToken>()).Returns(_order);
        _items.GetByIdAsync(100, 1, Arg.Any<CancellationToken>()).Returns(_menu);
        _discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int>());
    }

    private Task<Application.Orders.Dtos.OrderResponse> Run(Action<UpdateOrderLineRequest>? tweak = null, int id = 1)
    {
        var r = new UpdateOrderLineRequest { Id = id, Quantity = 2 };
        tweak?.Invoke(r);
        return new UpdateOrderLineCommandHandler(_lines, _orders, _stock, _user, Substitute.For<IAuditLogService>(),
            NullLogger<UpdateOrderLineCommandHandler>.Instance, _components, _items, _settings, _discounts, _cancellations)
            .Handle(new UpdateOrderLineCommand(r), default);
    }

    private void Allow(params string[] permissions)
    {
        foreach (var p in permissions) _user.HasPermission(p).Returns(true);
    }

    [Fact]
    public async Task Changing_the_quantity_reprices_the_line_and_the_order_and_moves_the_stock()
    {
        _line.IsStockDeducted = true;

        var r = await Run(x => { x.Quantity = 3; x.Note = " no salt "; });

        Assert.Equal(3, _line.Quantity);
        Assert.Equal(30, _line.LineTotal);
        Assert.Equal("no salt", _line.Note);
        Assert.Equal(35, _order.TotalAmount);
        Assert.Equal(35, r.TotalAmount);
        await _stock.Received(1).RestoreForOrderLineAsync(_line, Arg.Any<CancellationToken>());
        await _stock.Received(1).DeductForOrderLineAsync(_line, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(OrderLineStatus.InPreparation)]
    [InlineData(OrderLineStatus.Ready)]
    [InlineData(OrderLineStatus.Served)]
    public async Task Once_the_kitchen_started_the_quantity_cannot_be_lowered(OrderLineStatus status)
    {
        _line.Status = status;
        _line.IsStockDeducted = true;

        await Assert.ThrowsAsync<BadRequestException>(() => Run(x => x.Quantity = 1));

        Assert.Equal(2, _line.Quantity);
        Assert.Equal(20, _line.LineTotal);
        await _stock.DidNotReceive().RestoreForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
        await _orders.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(OrderLineStatus.InPreparation)]
    [InlineData(OrderLineStatus.Ready)]
    [InlineData(OrderLineStatus.Served)]
    public async Task Once_the_kitchen_started_the_quantity_can_still_be_raised_or_kept(OrderLineStatus status)
    {
        _line.Status = status;
        _line.PreparationType = PreparationType.Kitchen;

        await Run(x => x.Quantity = 2);
        var r = await Run(x => { x.Quantity = 4; x.Status = null; });

        Assert.Equal(4, _order.Lines.Where(l => l.MenuItemId == 100).Sum(l => l.Quantity));
        Assert.Equal(45, r.TotalAmount);
    }

    [Fact]
    public async Task Before_the_kitchen_started_the_quantity_can_be_lowered()
    {
        _line.Status = OrderLineStatus.Pending;
        await Run(x => x.Quantity = 1);
        Assert.Equal(1, _line.Quantity);
        Assert.Equal(10, _line.LineTotal);
    }

    [Fact]
    public async Task An_unchanged_quantity_does_not_touch_the_stock()
    {
        await Run();
        await _stock.DidNotReceive().RestoreForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
        await _stock.DidNotReceive().DeductForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_order_total_keeps_the_order_discount()
    {
        _order.DiscountAmount = 5;
        await Run(x => x.Quantity = 3);
        Assert.Equal(30, _order.TotalAmount);   // 30 + 5 - 5
    }

    [Fact]
    public async Task A_paid_cancelled_or_locked_order_and_a_missing_line_are_refused()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Run(id: 99));

        _order.Status = OrderStatus.Paid;
        await Assert.ThrowsAnyAsync<Exception>(() => Run());
        _order.Status = OrderStatus.Cancelled;
        await Assert.ThrowsAnyAsync<Exception>(() => Run());

        _order.Status = OrderStatus.Open;
        _order.IsBillLocked = true;
        await Assert.ThrowsAsync<BadRequestException>(() => Run());
    }

    [Fact]
    public async Task A_wrong_status_text_is_refused_and_a_right_one_is_applied()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Run(x => x.Status = "Flying"));
        await Run(x => x.Status = "ready");
        Assert.Equal(OrderLineStatus.Ready, _line.Status);
    }

    // ---- price ----

    [Fact]
    public async Task A_typed_price_is_ignored_without_the_change_price_permission()
    {
        await Run(x => x.UnitPrice = 99);
        Assert.Equal(10, _line.UnitPrice);
    }

    [Fact]
    public async Task With_the_change_price_permission_a_higher_price_is_taken_but_a_lower_one_needs_the_lower_permission()
    {
        Allow(AppPermissions.PosChangePrice);
        await Run(x => x.UnitPrice = 12);
        Assert.Equal(12, _line.UnitPrice);
        Assert.Equal(24, _line.LineTotal);

        await Assert.ThrowsAsync<BadRequestException>(() => Run(x => x.UnitPrice = 8));
        Assert.Equal(12, _line.UnitPrice);

        Allow(AppPermissions.PosLowerPrice);
        await Run(x => x.UnitPrice = 8);
        Assert.Equal(8, _line.UnitPrice);
    }

    [Fact]
    public async Task A_negative_price_is_always_refused()
    {
        Allow(AppPermissions.PosChangePrice, AppPermissions.PosLowerPrice);
        await Assert.ThrowsAsync<BadRequestException>(() => Run(x => x.UnitPrice = -1));
    }

    [Fact]
    public async Task A_price_list_can_be_picked_by_anyone_but_must_exist_on_the_product()
    {
        _menu.PackagePrice = 11;

        await Run(x => x.PriceType = MenuItemPriceType.Package);
        Assert.Equal(11, _line.UnitPrice);

        await Assert.ThrowsAnyAsync<Exception>(() => Run(x => x.PriceType = MenuItemPriceType.Special3));
    }

    [Fact]
    public async Task A_banquet_order_does_not_allow_a_price_change()
    {
        _order.IsBanquet = true;
        await Assert.ThrowsAsync<BadRequestException>(() => Run(x => x.UnitPrice = 12));
        await Assert.ThrowsAsync<BadRequestException>(() => Run(x => x.PriceType = MenuItemPriceType.Price));
        await Run(x => x.Quantity = 3);   // the quantity is still free to change
    }

    // ---- gifts and discounts ----

    [Fact]
    public async Task Gifts_and_line_discounts_need_the_discount_permission()
    {
        await Run(x => { x.IsGift = true; x.DiscountAmount = 5; });
        Assert.False(_line.IsGift);
        Assert.Equal(0, _line.DiscountAmount);
        Assert.Equal(20, _line.LineTotal);
    }

    [Fact]
    public async Task A_gift_costs_nothing_and_remembers_who_gave_it()
    {
        Allow(AppPermissions.DiscountApply);
        var r = await Run(x => x.IsGift = true);

        Assert.True(_line.IsGift);
        Assert.Equal(5, _line.GiftedByUserId);
        Assert.NotNull(_line.GiftedAtUtc);
        Assert.Equal(0, _line.LineTotal);
        Assert.Equal(5, r.TotalAmount);

        await Run(x => x.IsGift = false);
        Assert.Null(_line.GiftedByUserId);
        Assert.Equal(20, _line.LineTotal);
    }

    [Fact]
    public async Task A_line_discount_lowers_the_line_and_a_product_outside_discounts_refuses_it()
    {
        Allow(AppPermissions.DiscountApply);
        await Run(x => x.DiscountAmount = 4);
        Assert.Equal(16, _line.LineTotal);
        Assert.Equal(21, _order.TotalAmount);

        await Run(x => x.DiscountAmount = -3);   // negative means none
        Assert.Equal(0, _line.DiscountAmount);

        _discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int> { 100 });
        await Assert.ThrowsAsync<BadRequestException>(() => Run(x => x.DiscountAmount = 4));
    }

    // ---- sets ----

    [Fact]
    public async Task A_set_component_is_capped_by_its_limit_and_never_gets_a_price()
    {
        var set = new OrderLine { Id = 9, OrderId = 10, MenuItemId = 200, MenuItem = new MenuItem { Id = 200, Name = "Set" }, Quantity = 2, UnitPrice = 30, LineTotal = 60 };
        _line.ParentLineId = 9;
        _order.Lines.Add(set);
        _components.GetBySetMenuItemIdAsync(200, Arg.Any<CancellationToken>())
            .Returns(new List<MenuItemSetComponent> { new() { ComponentMenuItemId = 100, Quantity = 1, Limit = 2 } });

        await Assert.ThrowsAnyAsync<Exception>(() => Run(x => x.Quantity = 5));   // limit 2 x 2 sets = 4

        Allow(AppPermissions.PosChangePrice);
        await Run(x => { x.Quantity = 4; x.UnitPrice = 50; });
        Assert.Equal(4, _line.Quantity);
        Assert.Equal(0, _line.UnitPrice);
        Assert.Equal(0, _line.LineTotal);
    }

    /// <summary>Two sets on the order, the waiter kept the cola (one per set) and took the Fanta out.</summary>
    private OrderLine SetWithPickedCola()
    {
        _menu.IsSet = true;
        foreach (var (id, name) in new[] { (201, "Cola"), (202, "Fanta") })
            _menu.SetComponents.Add(new MenuItemSetComponent { ComponentMenuItemId = id, ComponentMenuItem = new MenuItem { Id = id, Name = name }, Quantity = 1 });
        var cola = new OrderLine { Id = 3, OrderId = 10, MenuItemId = 201, MenuItem = new MenuItem { Id = 201, Name = "Cola" }, ParentLineId = 1, Quantity = 2, PreparationType = PreparationType.None, Status = OrderLineStatus.Served, KitchenPrintedAt = DateTime.UtcNow, IsStockDeducted = true };
        _order.Lines.Add(cola);
        return cola;
    }

    [Fact]
    public async Task A_note_or_price_on_a_set_leaves_its_picks_alone()
    {
        var cola = SetWithPickedCola();
        Allow(AppPermissions.PosChangePrice);

        await Run(x => { x.Note = "az buzlu"; x.UnitPrice = 12; });

        Assert.Same(cola, Assert.Single(_order.Lines, l => l.ParentLineId == 1));
        Assert.Equal(2, cola.Quantity);
        Assert.Equal(OrderLineStatus.Served, cola.Status);
        Assert.NotNull(cola.KitchenPrintedAt);
        await _stock.DidNotReceive().RestoreForOrderLineAsync(cola, Arg.Any<CancellationToken>());
        _lines.DidNotReceive().Delete(Arg.Any<OrderLine>());
    }

    [Fact]
    public async Task More_sets_that_were_not_sent_yet_keep_the_picks()
    {
        var cola = SetWithPickedCola();
        cola.KitchenPrintedAt = null;
        cola.Status = OrderLineStatus.Ready;

        await Run(x => x.Quantity = 3);

        Assert.Same(cola, Assert.Single(_order.Lines, l => l.ParentLineId == 1));
        Assert.Equal(3, cola.Quantity);
        Assert.Equal(OrderLineStatus.Ready, cola.Status);
        Assert.Null(cola.KitchenPrintedAt);
        await _stock.Received(1).RestoreForOrderLineAsync(cola, Arg.Any<CancellationToken>());
        await _stock.Received(1).DeductForOrderLineAsync(cola, Arg.Any<CancellationToken>());
        await _lines.DidNotReceive().AddAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Fewer_sets_never_drop_a_pick_to_nothing()
    {
        var cola = SetWithPickedCola();
        cola.Quantity = 1;

        // The cola was already sent, so lowering the sets is a cancellation and needs its reason.
        await Run(x => { x.Quantity = 1; x.CancelReason = "Müştəri istəmədi"; });

        Assert.Equal(1, cola.Quantity);
    }

    [Fact]
    public async Task Raising_a_sent_line_puts_only_the_extra_on_a_new_unsent_line()
    {
        var sentAt = DateTime.UtcNow;
        _line.PreparationType = PreparationType.Kitchen;
        _line.KitchenPrintedAt = sentAt;
        _line.Note = "az duz";
        _line.UnitPrice = 12;
        _line.DiscountAmount = 3;
        OrderLine? added = null;
        await _lines.AddAsync(Arg.Do<OrderLine>(l => added = l), Arg.Any<CancellationToken>());

        var r = await Run(x => { x.Quantity = 5; x.Note = null; });

        Assert.Equal(2, _line.Quantity);
        Assert.Equal(sentAt, _line.KitchenPrintedAt);
        Assert.Equal(21, _line.LineTotal);
        Assert.Equal(3, added!.Quantity);
        Assert.Equal(12, added.UnitPrice);
        Assert.Equal(36, added.LineTotal);            // the discount stays where it was given
        Assert.Equal("az duz", added.Note);
        Assert.Null(added.KitchenPrintedAt);
        Assert.Equal(OrderLineStatus.Pending, added.Status);
        Assert.Equal(62, r.TotalAmount);
        await _stock.Received(1).DeductForOrderLineAsync(added, Arg.Any<CancellationToken>());
        await _stock.DidNotReceive().RestoreForOrderLineAsync(_line, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Raising_a_sent_set_adds_another_with_the_same_picks()
    {
        var cola = SetWithPickedCola();
        var added = new List<OrderLine>();
        await _lines.AddAsync(Arg.Do<OrderLine>(added.Add), Arg.Any<CancellationToken>());

        var r = await Run(x => x.Quantity = 3);

        Assert.Equal(2, _line.Quantity);
        Assert.Equal(2, cola.Quantity);
        Assert.NotNull(cola.KitchenPrintedAt);
        Assert.Equal(2, added.Count);
        Assert.Equal(1, added[0].Quantity);
        Assert.Equal(201, added[1].MenuItemId);
        Assert.Equal(1, added[1].Quantity);
        Assert.Same(added[0], added[1].ParentLine);
        Assert.Null(added[1].KitchenPrintedAt);
        Assert.Equal(35, r.TotalAmount);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_weighed_or_timed_line_is_corrected_where_it_is(bool weighed, bool timed)
    {
        if (weighed) _menu.UnitId = (int)UnitOfMeasure.Kg;
        _menu.IsTimeBased = timed;
        _line.KitchenPrintedAt = DateTime.UtcNow;

        await Run(x => x.Quantity = 3);

        Assert.Equal(3, _line.Quantity);
        await _lines.DidNotReceive().AddAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_note_stays_unless_it_is_cleared_on_purpose()
    {
        _line.Note = "az duz";

        await Run(x => x.Note = null);
        Assert.Equal("az duz", _line.Note);

        await Run(x => x.Note = "");
        Assert.Null(_line.Note);
    }

    [Fact]
    public void The_validator_needs_an_id_a_positive_quantity_and_short_texts()
    {
        var v = new UpdateOrderLineCommandValidator();
        UpdateOrderLineCommand Cmd(Action<UpdateOrderLineRequest> t)
        {
            var r = new UpdateOrderLineRequest { Id = 1, Quantity = 1 };
            t(r);
            return new UpdateOrderLineCommand(r);
        }

        Assert.True(v.Validate(Cmd(_ => { })).IsValid);
        Assert.False(v.Validate(Cmd(r => r.Id = 0)).IsValid);
        Assert.False(v.Validate(Cmd(r => r.Quantity = 0)).IsValid);
        Assert.False(v.Validate(Cmd(r => r.Note = new string('x', 501))).IsValid);
        Assert.False(v.Validate(Cmd(r => r.Status = new string('x', 51))).IsValid);
    }
}
