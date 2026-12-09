using Application.Common.Behaviors;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Discounts.Commands.ApplyToOrder;
using Application.Discounts.Commands.RemoveFromOrder;
using Application.Discounts.Commands.SetManual;
using Application.MenuItems.Commands.Create;
using Application.MenuItems.Commands.Update;
using Application.OrderLines.Commands.Add;
using Application.OrderLines.Commands.Delete;
using Application.OrderLines.Commands.Update;
using Application.Orders.Commands.Cancel;
using Application.Orders.Commands.Delete;
using Application.Orders.Commands.Pay;
using Application.Orders.Dtos;
using Application.Orders.Dtos.Request;
using Application.Order.Dtos.Request;
using Application.MenuItems.Dtos;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>
/// The rules that sit in front of the order commands: what a waiter may remove, which payment methods and products
/// the company allows, and that a bill with part payments stays as it was paid.
/// </summary>
public class OrderGuardBehaviorTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IMenuItemRepository _menuItems = Substitute.For<IMenuItemRepository>();
    private readonly IOrderPaymentRepository _payments = Substitute.For<IOrderPaymentRepository>();
    private readonly IOrderLineRepository _lines = Substitute.For<IOrderLineRepository>();
    private readonly CompanySettings _company = new() { CompanyId = 1 };
    private bool _reached;

    public OrderGuardBehaviorTests()
    {
        _user.CompanyId.Returns(1);
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(_company);
    }

    private RequestHandlerDelegate<string> Next() => () =>
    {
        _reached = true;
        return Task.FromResult("done");
    };

    private Task<string> Policy<T>(T request) where T : notnull =>
        new OrderPolicyBehavior<T, string>(_settings, _menuItems, _user).Handle(request, Next(), default);

    private Task<string> PartPaid<T>(T request) where T : notnull =>
        new PartialPaymentGuardBehavior<T, string>(_payments, _lines, _user).Handle(request, Next(), default);

    // ---- OrderPolicyBehavior ----

    [Fact]
    public async Task A_waiter_cannot_remove_or_cancel_when_the_company_forbids_it()
    {
        _company.WaiterCanCancel = false;
        _user.IsInRole(AppRoles.Waiter).Returns(true);

        await Assert.ThrowsAsync<BadRequestException>(() => Policy(new DeleteOrderLineCommand(5)));
        await Assert.ThrowsAsync<BadRequestException>(() => Policy(new DeleteOrderCommand(5)));
        await Assert.ThrowsAsync<BadRequestException>(() => Policy(new CancelOrderCommand(5)));
        Assert.False(_reached);
    }

    [Fact]
    public async Task A_manager_may_still_cancel_and_a_waiter_may_when_allowed()
    {
        _company.WaiterCanCancel = false;
        _user.IsInRole(AppRoles.Waiter).Returns(false);
        Assert.Equal("done", await Policy(new CancelOrderCommand(5)));

        _company.WaiterCanCancel = true;
        _user.IsInRole(AppRoles.Waiter).Returns(true);
        Assert.Equal("done", await Policy(new CancelOrderCommand(5)));
    }

    [Theory]
    [InlineData("Cash", false, true, true)]
    [InlineData("Card", true, false, true)]
    [InlineData("Credit", true, true, false)]
    public async Task A_payment_method_switched_off_in_the_settings_is_refused(string method, bool cash, bool card, bool credit)
    {
        _company.PaymentCashEnabled = cash;
        _company.PaymentCardEnabled = card;
        _company.PaymentCreditEnabled = credit;

        await Assert.ThrowsAsync<BadRequestException>(() => Policy(new PayOrderCommand(1, new PayOrderRequest { PaymentMethod = method })));
        Assert.False(_reached);
    }

    [Fact]
    public async Task An_enabled_payment_method_goes_through()
    {
        _company.PaymentCardEnabled = false;

        Assert.Equal("done", await Policy(new PayOrderCommand(1, new PayOrderRequest { PaymentMethod = "cash" })));
    }

    [Fact]
    public async Task An_item_without_a_code_cannot_be_sold_when_codes_are_required()
    {
        _company.RequireProductCode = true;
        _menuItems.GetByIdAsync(7, 1, Arg.Any<CancellationToken>()).Returns(new MenuItem { Id = 7, Name = "Çay", Barcode = null });

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            Policy(new AddOrderLineCommand(new AddOrderLineRequest { OrderId = 1, MenuItemId = 7, Quantity = 1 })));

        Assert.Contains("Çay", ex.Message);
    }

    [Fact]
    public async Task An_item_with_a_barcode_or_sold_by_weight_with_a_weight_code_can_be_sold()
    {
        _company.RequireProductCode = true;
        _menuItems.GetByIdAsync(7, 1, Arg.Any<CancellationToken>()).Returns(new MenuItem { Id = 7, Barcode = "4780001" });
        _menuItems.GetByIdAsync(8, 1, Arg.Any<CancellationToken>())
            .Returns(new MenuItem { Id = 8, UnitId = (int)UnitOfMeasure.Kg, WeightCode = "123" });

        Assert.Equal("done", await Policy(new AddOrderLineCommand(new AddOrderLineRequest { MenuItemId = 7, Quantity = 1 })));
        Assert.Equal("done", await Policy(new AddOrderLineCommand(new AddOrderLineRequest { MenuItemId = 8, Quantity = 1 })));
    }

    [Fact]
    public async Task A_new_or_edited_menu_item_needs_its_barcode_when_codes_are_required()
    {
        _company.RequireProductCode = true;

        await Assert.ThrowsAsync<BadRequestException>(() => Policy(new CreateMenuItemCommand(new CreateMenuItemRequest { Name = "Çay", Barcode = " " })));
        await Assert.ThrowsAsync<BadRequestException>(() => Policy(new UpdateMenuItemCommand(1, new UpdateMenuItemRequest { Name = "Çay", Barcode = null })));
        Assert.Equal("done", await Policy(new CreateMenuItemCommand(new CreateMenuItemRequest { Name = "Çay", Barcode = "123" })));
    }

    [Fact]
    public async Task Other_requests_and_companies_without_settings_are_not_touched()
    {
        _company.RequireProductCode = true;
        _company.WaiterCanCancel = false;
        Assert.Equal("done", await Policy(new SetManualDiscountCommand(1, DiscountType.Percentage, 10)));

        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns((CompanySettings?)null);
        Assert.Equal("done", await Policy(new CancelOrderCommand(5)));
    }

    // ---- PartialPaymentGuardBehavior ----

    private void LineOfOrder(int lineId, int orderId, int paidQuantity = 0, bool paidByAmount = false)
    {
        _lines.GetByIdAsync(lineId, 1, Arg.Any<CancellationToken>()).Returns(new OrderLine { Id = lineId, OrderId = orderId });
        _payments.GetPaidQuantityAsync(lineId, Arg.Any<CancellationToken>()).Returns(paidQuantity);
        _payments.AnyByAmountAsync(orderId, Arg.Any<CancellationToken>()).Returns(paidByAmount);
    }

    [Fact]
    public async Task A_paid_item_cannot_be_removed_and_a_bill_paid_by_amount_cannot_lose_any_item()
    {
        LineOfOrder(3, 1, paidQuantity: 2);
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new DeleteOrderLineCommand(3)));

        LineOfOrder(4, 1, paidByAmount: true);
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new DeleteOrderLineCommand(4)));
        Assert.False(_reached);

        LineOfOrder(5, 2);
        Assert.Equal("done", await PartPaid(new DeleteOrderLineCommand(5)));
    }

    [Fact]
    public async Task A_paid_item_keeps_its_quantity_price_and_discount()
    {
        LineOfOrder(3, 1, paidQuantity: 2);

        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 3, Quantity = 1 })));
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 3, Quantity = 2, UnitPrice = 1 })));
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 3, Quantity = 2, IsGift = true })));
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 3, Quantity = 2, DiscountAmount = 1 })));
        Assert.False(_reached);

        // more of the same item, or a note, is fine
        Assert.Equal("done", await PartPaid(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 3, Quantity = 3, Note = "az duzlu" })));
    }

    [Fact]
    public async Task On_a_bill_paid_by_amount_the_price_cannot_change_but_the_quantity_can_grow()
    {
        LineOfOrder(4, 1, paidByAmount: true);

        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 4, Quantity = 1, UnitPrice = 2 })));
        Assert.Equal("done", await PartPaid(new UpdateOrderLineCommand(new UpdateOrderLineRequest { Id = 4, Quantity = 2 })));
    }

    [Fact]
    public async Task A_part_paid_order_cannot_be_deleted_or_get_a_new_discount()
    {
        _payments.AnyForOrderAsync(9, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new DeleteOrderCommand(9)));
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new ApplyDiscountToOrderCommand { OrderId = 9, Code = "X" }));
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new SetManualDiscountCommand(9, DiscountType.FixedAmount, 5)));
        await Assert.ThrowsAsync<BadRequestException>(() => PartPaid(new RemoveDiscountFromOrderCommand { OrderId = 9 }));
        Assert.False(_reached);

        Assert.Equal("done", await PartPaid(new DeleteOrderCommand(10)));
    }
}
