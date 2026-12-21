using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.OrderLines.Commands.Add;
using Application.Orders.Dtos;
using Domain.Entities;
using Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>A product sold in sizes (20 / 30 / 35 sm): the size is always chosen, sets the price and names the line.</summary>
public class PizzaSizeTests
{
    private static MenuItem Pizza() => new()
    {
        Id = 5, CompanyId = 1, Name = "Margarita", Price = 0m, PreparationType = PreparationType.Kitchen,
        Variants =
        {
            new MenuItemVariant { Id = 1, MenuItemId = 5, Name = "20 sm", Price = 12m, Factor = 0.6m, IsActive = true },
            new MenuItemVariant { Id = 2, MenuItemId = 5, Name = "30 sm", Price = 18m, Factor = 1m, IsActive = true },
            new MenuItemVariant { Id = 3, MenuItemId = 5, Name = "35 sm", Price = 22m, Factor = 1.3m, IsActive = false },
        },
    };

    private static async Task<Order> Add(MenuItem item, int? variantId, bool banquet = false)
    {
        var order = new Order { Id = 10, CompanyId = 1, Status = OrderStatus.Open, IsBanquet = banquet, Table = new RestaurantTable { Name = "T" } };
        var orders = Substitute.For<IOrderRepository>();
        var menu = Substitute.For<IMenuItemRepository>();
        var user = Substitute.For<ICurrentUserService>();
        var settings = Substitute.For<ICompanySettingsRepository>();
        user.CompanyId.Returns(1);
        orders.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(order);
        menu.GetByIdAsync(Arg.Any<int>(), 1, Arg.Any<CancellationToken>()).Returns(item);
        var handler = new AddOrderLineCommandHandler(orders, Substitute.For<IOrderLineRepository>(), menu,
            Substitute.For<IRecipeStockDeductionService>(), user, Substitute.For<IAuditLogService>(),
            NullLogger<AddOrderLineCommandHandler>.Instance, settings);
        await handler.Handle(new AddOrderLineCommand(new AddOrderLineRequest { OrderId = 10, MenuItemId = 5, Quantity = 2, MenuItemVariantId = variantId }), default);
        return order;
    }

    [Fact]
    public async Task The_chosen_size_sets_the_price_the_name_and_the_factor()
    {
        var line = (await Add(Pizza(), 2)).Lines.Single();

        Assert.Equal(18m, line.UnitPrice);
        Assert.Equal(36m, line.LineTotal);
        Assert.Equal("Margarita (30 sm)", line.DisplayName);
        Assert.Equal(2, line.MenuItemVariantId);
        Assert.Equal(1m, line.VariantFactor);
    }

    [Fact]
    public async Task A_small_size_keeps_its_smaller_factor_on_the_line()
    {
        var line = (await Add(Pizza(), 1)).Lines.Single();

        Assert.Equal(0.6m, line.VariantFactor);
        Assert.Equal(12m, line.UnitPrice);
    }

    [Fact]
    public async Task A_product_with_sizes_cannot_be_added_without_one()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Add(Pizza(), null));
    }

    [Fact]
    public async Task A_size_switched_off_or_of_another_product_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Add(Pizza(), 3));
        await Assert.ThrowsAsync<BadRequestException>(() => Add(Pizza(), 999));
    }

    [Fact]
    public async Task A_product_without_sizes_is_sold_as_before()
    {
        var item = new MenuItem { Id = 5, CompanyId = 1, Name = "Soup", Price = 10m, PreparationType = PreparationType.Kitchen };
        var line = (await Add(item, null)).Lines.Single();

        Assert.Equal("Soup", line.DisplayName);
        Assert.Null(line.MenuItemVariantId);
        Assert.Equal(1m, line.VariantFactor);
    }
}
