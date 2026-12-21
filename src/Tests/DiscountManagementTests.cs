using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Discounts.Commands.ApplyToOrder;
using Application.Discounts.Commands.Create;
using Application.Discounts.Commands.Delete;
using Application.Discounts.Commands.RemoveFromOrder;
using Application.Discounts.Commands.SetManual;
using Application.Discounts.Commands.Update;
using Application.Discounts.Dtos;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class DiscountManagementTests
{
    private readonly IDiscountRepository _discounts = Substitute.For<IDiscountRepository>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public DiscountManagementTests()
    {
        _user.CompanyId.Returns(1);
        _discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int>());
    }

    private static CreateDiscountRequest Req(Action<CreateDiscountRequest>? tweak = null)
    {
        var r = new CreateDiscountRequest
        {
            Code = " happy ", Name = " Happy ", Type = "percentage", Value = 10,
            StartDate = new DateTime(2026, 1, 1, 15, 0, 0), EndDate = new DateTime(2026, 2, 1), StartTime = "17:00", EndTime = " "
        };
        tweak?.Invoke(r);
        return r;
    }

    private Task<DiscountResponse> Create(Action<CreateDiscountRequest>? tweak = null)
        => new CreateDiscountCommandHandler(_discounts, _user).Handle(new CreateDiscountCommand { Request = Req(tweak) }, default);

    [Fact]
    public async Task A_discount_is_created_active_with_an_upper_case_code_and_dates_without_time()
    {
        await Create();

        await _discounts.Received(1).AddAsync(
            Arg.Is<Discount>(d => d.CompanyId == 1 && d.Code == "HAPPY" && d.Name == "Happy" && d.Type == DiscountType.Percentage && d.IsActive
                && d.StartDate == new DateTime(2026, 1, 1) && d.StartTime == TimeSpan.FromHours(17) && d.EndTime == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_discount_without_a_code_is_allowed_for_a_happy_hour()
    {
        await Create(r => r.Code = null);
        await _discounts.Received(1).AddAsync(Arg.Is<Discount>(d => d.Code == ""), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("dup", 10, "Percentage")]
    [InlineData("a", 0, "Percentage")]
    [InlineData("a", -5, "FixedAmount")]
    [InlineData("a", 101, "Percentage")]
    [InlineData("a", 10, "Weird")]
    public async Task Bad_discounts_are_refused(string code, decimal value, string type)
    {
        _discounts.CodeExistsAsync("DUP", 1, null, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAnyAsync<Exception>(() => Create(r => { r.Code = code; r.Value = value; r.Type = type; }));
        await _discounts.DidNotReceive().AddAsync(Arg.Any<Discount>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_fixed_amount_over_100_is_fine_and_an_end_before_the_start_is_not()
    {
        await Create(r => { r.Type = "FixedAmount"; r.Value = 500; });
        await Assert.ThrowsAnyAsync<Exception>(() => Create(r => r.EndDate = new DateTime(2025, 12, 31)));
    }

    private Task<DiscountResponse> Update(int id = 5, Action<UpdateDiscountRequest>? tweak = null)
    {
        var r = new UpdateDiscountRequest
        {
            Code = " new ", Name = " New ", Type = "FixedAmount", Value = 3,
            StartDate = new DateTime(2026, 3, 1), EndDate = new DateTime(2026, 3, 31), IsActive = false
        };
        tweak?.Invoke(r);
        return new UpdateDiscountCommandHandler(_discounts, _user).Handle(new UpdateDiscountCommand { Id = id, Request = r }, default);
    }

    [Fact]
    public async Task Updating_changes_the_discount()
    {
        var d = new Discount { Id = 5, CompanyId = 1, Code = "OLD", IsActive = true };
        _discounts.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(d);

        await Update();

        Assert.Equal("NEW", d.Code);
        Assert.Equal(DiscountType.FixedAmount, d.Type);
        Assert.False(d.IsActive);
        _discounts.Received(1).Update(d);
    }

    [Fact]
    public async Task Updating_refuses_a_missing_discount_a_taken_code_bad_values_and_a_reversed_period()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Update(99));

        var d = new Discount { Id = 5, CompanyId = 1 };
        _discounts.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(d);
        await Assert.ThrowsAnyAsync<Exception>(() => Update(tweak: r => r.Value = 0));
        await Assert.ThrowsAnyAsync<Exception>(() => Update(tweak: r => { r.Type = "Percentage"; r.Value = 150; }));
        await Assert.ThrowsAnyAsync<Exception>(() => Update(tweak: r => r.EndDate = new DateTime(2026, 2, 1)));   // before the start
        _discounts.CodeExistsAsync("NEW", 1, 5, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAnyAsync<Exception>(() => Update());
        _discounts.DidNotReceive().Update(Arg.Any<Discount>());
    }

    [Fact]
    public async Task Deleting_needs_a_discount_of_the_callers_company()
    {
        var d = new Discount { Id = 5, CompanyId = 1 };
        _discounts.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(d);
        var h = new DeleteDiscountCommandHandler(_discounts, _user);

        await h.Handle(new DeleteDiscountCommand { Id = 5 }, default);
        _discounts.Received(1).Remove(d);
        await Assert.ThrowsAnyAsync<Exception>(() => h.Handle(new DeleteDiscountCommand { Id = 6 }, default));
    }

    // ---- on an order ----

    private static OrderLine Line(int id, decimal total, OrderLineStatus status = OrderLineStatus.Pending)
        => new() { Id = id, MenuItemId = id, Quantity = 1, UnitPrice = total, LineTotal = total, Status = status, MenuItem = new MenuItem { Name = "M" + id } };

    private Order Open(params OrderLine[] lines)
    {
        var order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Open, Lines = lines.ToList() };
        _orders.GetByIdWithLinesAsync(10, 1, Arg.Any<CancellationToken>()).Returns(order);
        return order;
    }

    [Fact]
    public async Task Removing_a_discount_restores_the_total_and_gives_the_use_back()
    {
        var order = Open(Line(1, 40), Line(2, 20), Line(3, 99, OrderLineStatus.Cancelled));
        var discount = new Discount { Id = 7, CompanyId = 1, UsedCount = 3 };
        order.DiscountId = 7; order.DiscountCode = "SALE"; order.DiscountAmount = 6; order.TotalAmount = 54;
        _discounts.GetByIdAsync(7, 1, Arg.Any<CancellationToken>()).Returns(discount);

        var r = await new RemoveDiscountFromOrderCommandHandler(_orders, _discounts, _user)
            .Handle(new RemoveDiscountFromOrderCommand { OrderId = 10 }, default);

        Assert.Equal(60, order.TotalAmount);
        Assert.Equal(0, order.DiscountAmount);
        Assert.Null(order.DiscountId);
        Assert.Null(order.DiscountCode);
        Assert.Equal(2, discount.UsedCount);
        Assert.Equal(60, r.TotalAmount);
    }

    [Fact]
    public async Task Removing_a_discount_from_a_paid_locked_or_missing_order_is_refused()
    {
        var h = new RemoveDiscountFromOrderCommandHandler(_orders, _discounts, _user);
        await Assert.ThrowsAnyAsync<Exception>(() => h.Handle(new RemoveDiscountFromOrderCommand { OrderId = 10 }, default));

        var order = Open(Line(1, 40));
        order.IsPaid = true;
        await Assert.ThrowsAnyAsync<Exception>(() => h.Handle(new RemoveDiscountFromOrderCommand { OrderId = 10 }, default));

        order.IsPaid = false;
        order.IsBillLocked = true;
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new RemoveDiscountFromOrderCommand { OrderId = 10 }, default));
    }

    private Task<decimal> Manual(DiscountType type, decimal value)
        => new SetManualDiscountCommandHandler(_orders, _discounts, _user).Handle(new SetManualDiscountCommand(10, type, value), default);

    [Fact]
    public async Task A_manual_percentage_is_taken_from_the_discountable_part_and_rounded()
    {
        var order = Open(Line(1, 33.33m), Line(2, 20));
        _discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int> { 2 });

        var amount = await Manual(DiscountType.Percentage, 15);

        Assert.Equal(5m, amount);                 // 15% of 33.33 = 4.9995 -> 5.00, the excluded line takes no part
        Assert.Equal(48.33m, order.TotalAmount);
        Assert.Equal("15%", order.DiscountCode);
        Assert.Null(order.DiscountId);
    }

    [Fact]
    public async Task A_manual_fixed_discount_cannot_exceed_the_discountable_total()
    {
        var order = Open(Line(1, 30));
        await Assert.ThrowsAsync<BadRequestException>(() => Manual(DiscountType.FixedAmount, 31));
        Assert.Equal(0, order.DiscountAmount);

        Assert.Equal(30m, await Manual(DiscountType.FixedAmount, 30));
        Assert.Equal(0, order.TotalAmount);
    }

    [Fact]
    public async Task A_manual_discount_replaces_a_code_discount_and_frees_its_use()
    {
        var order = Open(Line(1, 100));
        order.DiscountId = 7;
        var coded = new Discount { Id = 7, CompanyId = 1, UsedCount = 1 };
        _discounts.GetByIdAsync(7, 1, Arg.Any<CancellationToken>()).Returns(coded);

        await Manual(DiscountType.Percentage, 10);

        Assert.Equal(0, coded.UsedCount);
        Assert.Null(order.DiscountId);
        Assert.Equal(90m, order.TotalAmount);
    }

    [Fact]
    public async Task A_manual_discount_needs_products_that_take_part_and_an_open_unlocked_order()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Manual(DiscountType.Percentage, 10));

        var order = Open();
        await Assert.ThrowsAsync<BadRequestException>(() => Manual(DiscountType.Percentage, 10));   // empty order

        order.Lines.Add(Line(1, 10));
        _discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int> { 1 });
        await Assert.ThrowsAsync<BadRequestException>(() => Manual(DiscountType.Percentage, 10));   // every product excluded

        _discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int>());
        order.Status = OrderStatus.Paid;
        await Assert.ThrowsAsync<BadRequestException>(() => Manual(DiscountType.Percentage, 10));
        order.Status = OrderStatus.Open;
        order.IsBillLocked = true;
        await Assert.ThrowsAsync<BadRequestException>(() => Manual(DiscountType.Percentage, 10));
    }

    [Fact]
    public void The_manual_discount_validator_limits_the_value()
    {
        var v = new SetManualDiscountCommandValidator();
        Assert.True(v.Validate(new SetManualDiscountCommand(1, DiscountType.Percentage, 100)).IsValid);
        Assert.False(v.Validate(new SetManualDiscountCommand(1, DiscountType.Percentage, 101)).IsValid);
        Assert.True(v.Validate(new SetManualDiscountCommand(1, DiscountType.FixedAmount, 500)).IsValid);
        Assert.False(v.Validate(new SetManualDiscountCommand(1, DiscountType.FixedAmount, 0)).IsValid);
        Assert.False(v.Validate(new SetManualDiscountCommand(0, DiscountType.FixedAmount, 5)).IsValid);
    }

    // ---- the happy-hour window follows the business clock ----

    [Fact]
    public async Task A_happy_hour_window_is_checked_on_the_business_clock()
    {
        var now = BusinessTime.Now;
        var discount = new Discount
        {
            Id = 1, Code = "HH", Type = DiscountType.Percentage, Value = 10, IsActive = true,
            StartDate = now.Date.AddDays(-1), EndDate = now.Date.AddDays(1),
            StartTime = Wrap(now.TimeOfDay - TimeSpan.FromHours(1)), EndTime = Wrap(now.TimeOfDay + TimeSpan.FromHours(1))
        };
        _discounts.GetByCodeAsync("HH", 1, Arg.Any<CancellationToken>()).Returns(discount);
        Open(Line(1, 100));
        var h = new ApplyDiscountToOrderCommandHandler(_orders, _discounts, _user);

        var ok = await h.Handle(new ApplyDiscountToOrderCommand { OrderId = 10, Code = "hh" }, default);
        Assert.Equal(10m, ok.DiscountAmount);

        discount.StartTime = Wrap(now.TimeOfDay + TimeSpan.FromHours(2));
        discount.EndTime = Wrap(now.TimeOfDay + TimeSpan.FromHours(3));
        discount.UsedCount = 0;
        _orders.GetByIdWithLinesAsync(10, 1, Arg.Any<CancellationToken>()).Returns(new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Open, Lines = [Line(1, 100)] });
        await Assert.ThrowsAnyAsync<Exception>(() => h.Handle(new ApplyDiscountToOrderCommand { OrderId = 10, Code = "hh" }, default));
    }

    private static TimeSpan Wrap(TimeSpan t) => TimeSpan.FromTicks(((t.Ticks % TimeSpan.TicksPerDay) + TimeSpan.TicksPerDay) % TimeSpan.TicksPerDay);
}
