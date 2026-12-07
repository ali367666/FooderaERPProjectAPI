using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.QuickSales.Commands.Create;
using Application.QuickSales.Dtos;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class QuickSaleTests
{
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private readonly IEmployeeRepository _employees = Substitute.For<IEmployeeRepository>();
    private readonly IMenuItemRepository _items = Substitute.For<IMenuItemRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IRecipeStockDeductionService _stock = Substitute.For<IRecipeStockDeductionService>();
    private readonly IOrderPaymentService _payment = Substitute.For<IOrderPaymentService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly IDbContextTransaction _tx = Substitute.For<IDbContextTransaction>();
    private readonly Dictionary<int, MenuItem> _menu = new();

    public QuickSaleTests()
    {
        _user.CompanyId.Returns(1);
        _employees.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 3, CompanyId = 1 });
        _tables.RestaurantExistsAsync(1, 2, Arg.Any<CancellationToken>()).Returns(true);
        _uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_tx);
        _items.GetByIdsAsync(Arg.Any<IReadOnlyCollection<int>>(), 1, Arg.Any<CancellationToken>())
            .Returns(c => _menu.Where(m => c.Arg<IReadOnlyCollection<int>>().Contains(m.Key)).Select(m => m.Value).ToList());
        AddItem(100, 5m);
        AddItem(101, 2.5m);
    }

    private void AddItem(int id, decimal price, Action<MenuItem>? tweak = null)
    {
        var item = new MenuItem { Id = id, CompanyId = 1, Name = "M" + id, Price = price, IsActive = true, PreparationType = PreparationType.None };
        tweak?.Invoke(item);
        _menu[id] = item;
    }

    private Task<QuickSaleResponse> Sell(Action<QuickSaleRequest>? tweak = null, params (int id, int qty)[] items)
    {
        var r = new QuickSaleRequest
        {
            RestaurantId = 2, WaiterId = 3, PaymentMethod = "cash", PaidAmount = 20, Note = "  ",
            Items = (items.Length == 0 ? [(100, 2)] : items).Select(i => new QuickSaleItemRequest { MenuItemId = i.id, Quantity = i.qty }).ToList()
        };
        tweak?.Invoke(r);
        return new QuickSaleCommandHandler(_orders, _tables, _employees, _items, _settings, _stock, _payment, _user,
            Substitute.For<IAuditLogService>(), _uow, Substitute.For<IMediator>(), NullLogger<QuickSaleCommandHandler>.Instance)
            .Handle(new QuickSaleCommand(r), default);
    }

    [Fact]
    public async Task A_dish_of_another_branch_cannot_be_sold()
    {
        AddItem(110, 3m, m => m.Branches.Add(new MenuItemBranch { RestaurantId = 9 }));

        await Assert.ThrowsAsync<BadRequestException>(() => Sell(items: [(110, 1)]));
        await _orders.DidNotReceive().AddAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_quick_sale_is_served_stocked_paid_and_committed_in_one_transaction()
    {
        Order? saved = null;
        await _orders.AddAsync(Arg.Do<Order>(o => saved = o), Arg.Any<CancellationToken>());

        var r = await Sell(items: [(100, 2), (101, 1)]);

        Assert.Equal(12.5m, r.TotalAmount);
        Assert.NotNull(saved);
        Assert.Equal(OrderStatus.Served, saved!.Status);
        Assert.Equal(1, saved.CompanyId);
        Assert.Equal(3, saved.WaiterId);
        Assert.Null(saved.Note);
        Assert.Equal(2, saved.Lines.Count);
        Assert.All(saved.Lines, l => Assert.Equal(OrderLineStatus.Ready, l.Status));   // nothing to prepare
        await _stock.Received(2).DeductForOrderLineAsync(Arg.Any<OrderLine>(), Arg.Any<CancellationToken>());
        await _payment.Received(1).PayAsync(saved, null, null, PaymentMethod.Cash, 20m, false, null, Arg.Any<CancellationToken>());
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_same_product_tapped_twice_is_one_line_and_a_product_to_prepare_waits_for_the_kitchen()
    {
        AddItem(102, 4m, m => m.PreparationType = PreparationType.Kitchen);
        Order? saved = null;
        await _orders.AddAsync(Arg.Do<Order>(o => saved = o), Arg.Any<CancellationToken>());

        await Sell(items: [(102, 1), (102, 2)]);

        var line = Assert.Single(saved!.Lines);
        Assert.Equal(3, line.Quantity);
        Assert.Equal(12m, line.LineTotal);
        Assert.Equal(OrderLineStatus.Pending, line.Status);
    }

    [Fact]
    public async Task A_set_adds_its_components_free_of_charge_under_the_set_line()
    {
        var tea = new MenuItem { Id = 200, Name = "Tea", PreparationType = PreparationType.None };
        AddItem(103, 10m, m =>
        {
            m.IsSet = true;
            m.SetComponents.Add(new MenuItemSetComponent { ComponentMenuItemId = 200, ComponentMenuItem = tea, Quantity = 2 });
        });
        Order? saved = null;
        await _orders.AddAsync(Arg.Do<Order>(o => saved = o), Arg.Any<CancellationToken>());

        var r = await Sell(items: [(103, 3)]);

        Assert.Equal(30m, r.TotalAmount);
        Assert.Equal(2, saved!.Lines.Count);
        var child = saved.Lines.Single(l => l.ParentLine is not null);
        Assert.Equal(6, child.Quantity);
        Assert.Equal(0, child.LineTotal);
    }

    [Fact]
    public async Task A_set_sold_quickly_leaves_out_what_the_branch_does_not_sell()
    {
        var fish = new MenuItem { Id = 201, Name = "Fish", PreparationType = PreparationType.None };
        fish.Branches.Add(new MenuItemBranch { MenuItemId = 201, RestaurantId = 999 });
        AddItem(103, 10m, m =>
        {
            m.IsSet = true;
            m.SetComponents.Add(new MenuItemSetComponent { ComponentMenuItemId = 201, ComponentMenuItem = fish, Quantity = 1 });
        });
        Order? saved = null;
        await _orders.AddAsync(Arg.Do<Order>(o => saved = o), Arg.Any<CancellationToken>());

        await Sell(items: [(103, 1)]);

        Assert.Single(saved!.Lines);
    }

    [Fact]
    public async Task The_shared_take_away_table_is_created_once_and_then_reused()
    {
        await Sell();
        await _tables.Received(1).AddAsync(Arg.Is<RestaurantTable>(t => t.Name == QuickSaleCommandHandler.SharedTableName && t.Type == RestaurantTableType.TakeAway), Arg.Any<CancellationToken>());

        _tables.ClearReceivedCalls();
        _tables.GetVirtualAsync(1, 2, RestaurantTableType.TakeAway, QuickSaleCommandHandler.SharedTableName, Arg.Any<CancellationToken>())
            .Returns(new RestaurantTable { Id = 9, Name = QuickSaleCommandHandler.SharedTableName });
        await Sell();
        await _tables.DidNotReceive().AddAsync(Arg.Any<RestaurantTable>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Credit")]
    [InlineData("Transfer")]
    [InlineData("nonsense")]
    [InlineData("")]
    public async Task Only_cash_or_card_are_accepted(string method)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Sell(r => r.PaymentMethod = method));
        await _payment.DidNotReceiveWithAnyArgs().PayAsync(default!, default, default, default, default, default, default, default);
    }

    [Fact]
    public async Task A_card_payment_passes_the_bank_and_fiscal_flag_on()
    {
        await Sell(r => { r.PaymentMethod = "Card"; r.BankId = 4; r.IsFiscal = true; });
        await _payment.Received(1).PayAsync(Arg.Any<Order>(), null, null, PaymentMethod.Card, Arg.Any<decimal>(), true, 4, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_waiter_or_branch_or_product_is_refused_before_anything_is_saved()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Sell(r => r.WaiterId = 99));
        await Assert.ThrowsAsync<BadRequestException>(() => Sell(r => r.RestaurantId = 99));
        await Assert.ThrowsAsync<BadRequestException>(() => Sell(items: [(999, 1)]));
        await _orders.DidNotReceive().AddAsync(Arg.Any<Order>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_waiter_of_another_company_is_refused()
    {
        _employees.GetByIdAsync(8, 1, Arg.Any<CancellationToken>()).Returns(new Employee { Id = 8, CompanyId = 2 });
        await Assert.ThrowsAsync<BadRequestException>(() => Sell(r => r.WaiterId = 8));
    }

    [Fact]
    public async Task An_inactive_or_time_based_product_cannot_be_sold_quickly()
    {
        AddItem(104, 1m, m => m.IsActive = false);
        AddItem(105, 1m, m => m.IsTimeBased = true);
        await Assert.ThrowsAsync<BadRequestException>(() => Sell(items: [(104, 1)]));
        await Assert.ThrowsAsync<BadRequestException>(() => Sell(items: [(105, 1)]));
    }

    [Fact]
    public void The_validator_needs_ids_items_and_positive_quantities()
    {
        var v = new QuickSaleCommandValidator();
        QuickSaleCommand Cmd(Action<QuickSaleRequest> t)
        {
            var r = new QuickSaleRequest { RestaurantId = 1, WaiterId = 1, PaymentMethod = "Cash", Items = [new QuickSaleItemRequest { MenuItemId = 1, Quantity = 1 }] };
            t(r);
            return new QuickSaleCommand(r);
        }

        Assert.True(v.Validate(Cmd(_ => { })).IsValid);
        Assert.False(v.Validate(Cmd(r => r.RestaurantId = 0)).IsValid);
        Assert.False(v.Validate(Cmd(r => r.WaiterId = 0)).IsValid);
        Assert.False(v.Validate(Cmd(r => r.Items.Clear())).IsValid);
        Assert.False(v.Validate(Cmd(r => r.Items[0].Quantity = 0)).IsValid);
        Assert.False(v.Validate(Cmd(r => r.PaymentMethod = "")).IsValid);
        Assert.False(v.Validate(Cmd(r => r.Note = new string('x', 1001))).IsValid);
    }
}
