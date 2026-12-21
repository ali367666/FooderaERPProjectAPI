using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Counterparty.Commands;
using Application.Counterparty.Dtos;
using Application.Discounts.Commands.ApplyToOrder;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class ApplyDiscountTests
{
    private sealed class Fixture
    {
        public IOrderRepository Orders = Substitute.For<IOrderRepository>();
        public IDiscountRepository Discounts = Substitute.For<IDiscountRepository>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();

        public Fixture(Order? order, Discount? discount = null, HashSet<int>? excluded = null)
        {
            User.CompanyId.Returns(1);
            Orders.GetByIdWithLinesAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(order);
            Discounts.GetByCodeAsync(Arg.Any<string>(), 1, Arg.Any<CancellationToken>()).Returns(discount);
            Discounts.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(discount);
            Discounts.GetDiscountExcludedMenuItemIdsAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(excluded ?? new HashSet<int>());
        }

        public ApplyDiscountToOrderCommandHandler Handler() => new(Orders, Discounts, User);
    }

    private static OrderLine Line(int id, int menuItemId, decimal total, OrderLineStatus status = OrderLineStatus.Pending) =>
        new() { Id = id, MenuItemId = menuItemId, Quantity = 1, UnitPrice = total, LineTotal = total, Status = status, MenuItem = new MenuItem { Name = "M" + menuItemId } };

    private static Order Open(params OrderLine[] lines) => new() { Id = 10, CompanyId = 1, Status = OrderStatus.Open, Lines = lines.ToList() };

    private static Discount Pct(decimal value, int id = 1) => new()
    {
        Id = id, Code = "SALE", Name = "Sale", Type = DiscountType.Percentage, Value = value, IsActive = true,
        StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1)
    };

    private static ApplyDiscountToOrderCommand Cmd(string? code = "sale", int? discountId = null) =>
        new() { OrderId = 10, Code = code, DiscountId = discountId };

    [Fact]
    public async Task A_percentage_discount_is_taken_off_the_total_by_code()
    {
        var order = Open(Line(1, 1, 60m), Line(2, 2, 40m));
        var f = new Fixture(order, Pct(10));

        var response = await f.Handler().Handle(Cmd(), default);

        Assert.Equal(10m, order.DiscountAmount);
        Assert.Equal(90m, order.TotalAmount);
        Assert.Equal("SALE", response.DiscountCode);
    }

    [Fact]
    public async Task A_fixed_discount_is_capped_at_what_takes_part_in_discounts()
    {
        var order = Open(Line(1, 1, 30m));
        var f = new Fixture(order, new Discount { Id = 1, Code = "SALE", Type = DiscountType.FixedAmount, Value = 50m, IsActive = true, StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1) });

        await f.Handler().Handle(Cmd(), default);

        Assert.Equal(30m, order.DiscountAmount);
        Assert.Equal(0m, order.TotalAmount);
    }

    [Fact]
    public async Task The_maximum_discount_amount_caps_a_percentage()
    {
        var order = Open(Line(1, 1, 200m));
        var discount = Pct(50);
        discount.MaxDiscountAmount = 20m;
        var f = new Fixture(order, discount);

        await f.Handler().Handle(Cmd(), default);

        Assert.Equal(20m, order.DiscountAmount);
    }

    [Fact]
    public async Task Excluded_products_are_left_out_of_the_discount_base()
    {
        var order = Open(Line(1, 1, 60m), Line(2, 2, 40m));
        var f = new Fixture(order, Pct(10), excluded: new HashSet<int> { 2 });

        await f.Handler().Handle(Cmd(), default);

        Assert.Equal(6m, order.DiscountAmount);   // 10% of 60 only
        Assert.Equal(94m, order.TotalAmount);
    }

    [Fact]
    public async Task When_every_product_is_excluded_the_discount_is_refused()
    {
        var order = Open(Line(1, 1, 60m));
        var f = new Fixture(order, Pct(10), excluded: new HashSet<int> { 1 });

        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task Cancelled_lines_do_not_count()
    {
        var order = Open(Line(1, 1, 50m), Line(2, 2, 50m, OrderLineStatus.Cancelled));
        var f = new Fixture(order, Pct(10));

        await f.Handler().Handle(Cmd(), default);

        Assert.Equal(5m, order.DiscountAmount);
    }

    [Fact]
    public async Task Using_a_discount_counts_one_use_and_applying_it_again_does_not_count_twice()
    {
        var order = Open(Line(1, 1, 100m));
        var discount = Pct(10);
        var f = new Fixture(order, discount);

        await f.Handler().Handle(Cmd(), default);
        await f.Handler().Handle(Cmd(), default);

        Assert.Equal(1, discount.UsedCount);
    }

    [Fact]
    public async Task Switching_discounts_gives_the_old_ones_use_back()
    {
        var order = Open(Line(1, 1, 100m));
        order.DiscountId = 5;
        var old = Pct(5, id: 5);
        old.UsedCount = 3;
        var next = Pct(10, id: 6);
        var f = new Fixture(order, next);
        f.Discounts.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(old);

        await f.Handler().Handle(Cmd(), default);

        Assert.Equal(2, old.UsedCount);
        Assert.Equal(1, next.UsedCount);
        Assert.Equal(6, order.DiscountId);
    }

    [Fact]
    public async Task A_discount_that_ran_out_of_uses_is_refused()
    {
        var discount = Pct(10);
        discount.MaxUsageCount = 5;
        discount.UsedCount = 5;
        var f = new Fixture(Open(Line(1, 1, 100m)), discount);

        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task An_inactive_or_out_of_date_discount_is_refused()
    {
        var inactive = Pct(10);
        inactive.IsActive = false;
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Open(Line(1, 1, 100m)), inactive).Handler().Handle(Cmd(), default));

        var expired = Pct(10);
        expired.EndDate = DateTime.UtcNow.AddDays(-1);
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Open(Line(1, 1, 100m)), expired).Handler().Handle(Cmd(), default));

        var future = Pct(10);
        future.StartDate = DateTime.UtcNow.AddDays(2);
        future.EndDate = DateTime.UtcNow.AddDays(5);
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Open(Line(1, 1, 100m)), future).Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task The_minimum_order_amount_must_be_reached()
    {
        var discount = Pct(10);
        discount.MinOrderAmount = 150m;
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Open(Line(1, 1, 100m)), discount).Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task A_paid_or_cancelled_order_gets_no_discount()
    {
        var paid = Open(Line(1, 1, 100m));
        paid.IsPaid = true;
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(paid, Pct(10)).Handler().Handle(Cmd(), default));

        var cancelled = Open(Line(1, 1, 100m));
        cancelled.Status = OrderStatus.Cancelled;
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(cancelled, Pct(10)).Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task A_locked_bill_refuses_a_discount()
    {
        var order = Open(Line(1, 1, 100m));
        order.IsBillLocked = true;
        await Assert.ThrowsAsync<BadRequestException>(() => new Fixture(order, Pct(10)).Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task An_empty_code_and_no_discount_id_is_refused()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Open(Line(1, 1, 100m)), Pct(10)).Handler().Handle(Cmd(code: "  "), default));
    }

    [Fact]
    public async Task An_unknown_code_or_missing_order_is_refused()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(Open(Line(1, 1, 100m)), null).Handler().Handle(Cmd(), default));
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(null, Pct(10)).Handler().Handle(Cmd(), default));
    }
}

public class CounterpartyDebtTests
{
    private static (ICounterpartyRepository Repo, ICurrentUserService User, Counterparty Customer) Setup(decimal debt)
    {
        var customer = new Counterparty { Id = 4, Name = "Regular", CurrentDebtAmount = debt };
        var repo = Substitute.For<ICounterpartyRepository>();
        repo.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(customer);
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        user.UserId.Returns(5);
        return (repo, user, customer);
    }

    [Fact]
    public async Task Adding_debt_raises_the_balance_and_records_it_rounded()
    {
        var (repo, user, customer) = Setup(10m);

        await new AddCounterpartyDebtCommandHandler(repo, user)
            .Handle(new AddCounterpartyDebtCommand(4, new AddCounterpartyDebtRequest { Amount = 5.005m, Note = " tab " }), default);

        Assert.Equal(15.01m, customer.CurrentDebtAmount);
        await repo.Received(1).AddDebtEntryAsync(
            Arg.Is<CounterpartyDebtEntry>(e => e.Type == CounterpartyDebtEntryType.Added && e.Amount == 5.01m && e.BalanceAfter == 15.01m && e.Note == "tab"),
            Arg.Any<CancellationToken>());
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Adding_debt_to_a_customer_of_another_company_fails()
    {
        var (repo, user, _) = Setup(10m);
        repo.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns((Counterparty?)null);

        await Assert.ThrowsAnyAsync<Exception>(() => new AddCounterpartyDebtCommandHandler(repo, user)
            .Handle(new AddCounterpartyDebtCommand(4, new AddCounterpartyDebtRequest { Amount = 5m }), default));
    }

    [Fact]
    public async Task Adjusting_sets_the_new_balance_and_records_the_difference()
    {
        var (repo, user, customer) = Setup(100m);

        await new AdjustCounterpartyDebtCommandHandler(repo, user)
            .Handle(new AdjustCounterpartyDebtCommand(4, new AdjustCounterpartyDebtRequest { NewDebtAmount = 60m, Note = "paid" }), default);

        Assert.Equal(60m, customer.CurrentDebtAmount);
        await repo.Received(1).AddDebtEntryAsync(
            Arg.Is<CounterpartyDebtEntry>(e => e.Type == CounterpartyDebtEntryType.Adjusted && e.Amount == -40m && e.BalanceAfter == 60m),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Adjusting_to_the_same_balance_records_nothing()
    {
        var (repo, user, _) = Setup(100m);

        await new AdjustCounterpartyDebtCommandHandler(repo, user)
            .Handle(new AdjustCounterpartyDebtCommand(4, new AdjustCounterpartyDebtRequest { NewDebtAmount = 100m }), default);

        await repo.DidNotReceive().AddDebtEntryAsync(Arg.Any<CounterpartyDebtEntry>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Adjusting_a_missing_customer_fails()
    {
        var (repo, user, _) = Setup(100m);
        repo.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns((Counterparty?)null);

        await Assert.ThrowsAnyAsync<Exception>(() => new AdjustCounterpartyDebtCommandHandler(repo, user)
            .Handle(new AdjustCounterpartyDebtCommand(4, new AdjustCounterpartyDebtRequest { NewDebtAmount = 1m }), default));
    }
}
