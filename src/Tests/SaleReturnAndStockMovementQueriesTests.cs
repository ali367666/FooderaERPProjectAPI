using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.SaleReturn;
using Application.StockMovements;
using Application.StockMovements.Dtos.Response;
using Application.StockMovements.Queries.GetStockMovementCards;
using Application.StockMovements.Queries.SearchStockMovements;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class SaleReturnQueriesTests
{
    private readonly ISaleReturnRepository _repo = Substitute.For<ISaleReturnRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public SaleReturnQueriesTests() => _user.CompanyId.Returns(1);

    private static Order PaidOrder()
    {
        var order = new Order { Id = 10, CompanyId = 1, RestaurantId = 2, OrderNumber = "N1", Status = OrderStatus.Paid, DiscountAmount = 5 };
        order.Lines.Add(new OrderLine { Id = 1, MenuItemId = 100, Quantity = 3, ReturnedQuantity = 1, LineTotal = 30, MenuItem = new MenuItem { Name = "Plov" } });
        order.Lines.Add(new OrderLine { Id = 2, MenuItemId = 101, Quantity = 1, LineTotal = 20, MenuItem = new MenuItem { Name = "Tea" } });
        order.Lines.Add(new OrderLine { Id = 3, MenuItemId = 102, Quantity = 1, LineTotal = 99, Status = OrderLineStatus.Cancelled, MenuItem = new MenuItem { Name = "Gone" } });
        return order;
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_barcode_is_refused(string code)
    {
        var handler = new FindReturnableOrderQueryHandler(_repo, _user);
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(new FindReturnableOrderQuery(code), default));
    }

    [Fact]
    public async Task An_unknown_barcode_is_not_found()
    {
        _repo.FindPaidOrderForReturnAsync(1, "X", Arg.Any<CancellationToken>()).Returns((Order?)null);
        var handler = new FindReturnableOrderQueryHandler(_repo, _user);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new FindReturnableOrderQuery("X"), default));
    }

    [Fact]
    public async Task The_returnable_order_shows_what_is_left_to_return_after_the_discount()
    {
        _repo.FindPaidOrderForReturnAsync(1, "X", Arg.Any<CancellationToken>()).Returns(PaidOrder());
        _repo.GetByOrderIdAsync(1, 10, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.SaleReturn>
        {
            new() { Id = 1, OrderId = 10, ReturnNumber = "R1", TotalAmount = 9 }
        });

        var result = await new FindReturnableOrderQueryHandler(_repo, _user).Handle(new FindReturnableOrderQuery("X"), default);

        Assert.Equal(2, result.Lines.Count);                 // the cancelled line is not returnable
        var plov = result.Lines.Single(l => l.OrderLineId == 1);
        Assert.Equal(2, plov.ReturnableQuantity);            // 3 sold, 1 already returned
        Assert.Equal(9m, plov.RefundUnitAmount);             // 10 per unit x 90% paid
        Assert.Equal(9m, result.ReturnedAmount);
        Assert.Single(result.Returns);
    }

    [Fact]
    public async Task A_fully_returned_line_has_nothing_left()
    {
        var order = PaidOrder();
        order.Lines.First().ReturnedQuantity = 5; // more than sold: never negative
        _repo.FindPaidOrderForReturnAsync(1, "X", Arg.Any<CancellationToken>()).Returns(order);
        _repo.GetByOrderIdAsync(1, 10, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.SaleReturn>());

        var result = await new FindReturnableOrderQueryHandler(_repo, _user).Handle(new FindReturnableOrderQuery("X"), default);

        Assert.Equal(0, result.Lines.Single(l => l.OrderLineId == 1).ReturnableQuantity);
    }

    [Fact]
    public async Task A_discount_above_the_subtotal_refunds_nothing_and_an_empty_order_does_not_divide_by_zero()
    {
        var order = new Order { Id = 10, OrderNumber = "N", DiscountAmount = 500 };
        order.Lines.Add(new OrderLine { Id = 1, Quantity = 1, LineTotal = 50, MenuItem = new MenuItem { Name = "A" } });
        _repo.FindPaidOrderForReturnAsync(1, "X", Arg.Any<CancellationToken>()).Returns(order);
        _repo.GetByOrderIdAsync(1, 10, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.SaleReturn>());
        var result = await new FindReturnableOrderQueryHandler(_repo, _user).Handle(new FindReturnableOrderQuery("X"), default);
        Assert.Equal(0m, result.Lines.Single().RefundUnitAmount);

        var empty = new Order { Id = 11, OrderNumber = "E" };
        _repo.FindPaidOrderForReturnAsync(1, "E", Arg.Any<CancellationToken>()).Returns(empty);
        _repo.GetByOrderIdAsync(1, 11, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.SaleReturn>());
        Assert.Empty((await new FindReturnableOrderQueryHandler(_repo, _user).Handle(new FindReturnableOrderQuery("E"), default)).Lines);
    }

    [Fact]
    public async Task The_return_list_maps_lines_and_asks_for_this_company_and_branch()
    {
        var from = new DateTime(2026, 1, 1);
        var to = new DateTime(2026, 1, 31);
        _repo.GetBetweenAsync(1, 2, from, to, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.SaleReturn>
        {
            new()
            {
                Id = 4, ReturnNumber = "R4", OrderId = 10, PaymentMethod = PaymentMethod.Cash, TotalAmount = 9, RestockItems = true,
                Order = new Order { OrderNumber = "N1" },
                Lines = { new SaleReturnLine { OrderLineId = 1, Quantity = 1, Amount = 9, MenuItem = new MenuItem { Name = "Plov" } } }
            }
        });

        var result = await new GetSaleReturnsQueryHandler(_repo, _user).Handle(new GetSaleReturnsQuery(2, from, to), default);

        var r = Assert.Single(result);
        Assert.Equal("R4", r.ReturnNumber);
        Assert.Equal("N1", r.OrderNumber);
        Assert.Equal("Cash", r.PaymentMethod);
        Assert.Equal("Plov", Assert.Single(r.Lines).MenuItemName);
    }
}

public class StockMovementQueriesTests
{
    private readonly IStockMovementRepository _repo = Substitute.For<IStockMovementRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    private static StockMovement Movement(StockMovementType type, StockMovementSourceType source) => new()
    {
        Id = 1, CompanyId = 1, Type = type, SourceType = source, Quantity = 3,
        StockItem = new StockItem { Name = "Flour" }, Warehouse = new Warehouse { Name = "Main" },
        ToWarehouse = new Warehouse { Name = "Bar" }
    };

    [Fact]
    public async Task The_cards_are_scoped_to_the_callers_company_and_the_business_day_window()
    {
        _user.CompanyId.Returns(3);
        var expected = new StockMovementCards(10, 2, 1, 4);
        _repo.GetCardsAsync(3, Arg.Any<DateTime?>(), Arg.Any<DateTime?>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(expected);
        var from = new DateTime(2026, 3, 1);
        var to = new DateTime(2026, 3, 2);

        var result = await new GetStockMovementCardsQueryHandler(_repo, _user).Handle(new GetStockMovementCardsQuery(from, to), default);

        Assert.Equal(expected, result);
        await _repo.Received(1).GetCardsAsync(3, ReportPeriodResolver.StoreFromUtc(from), ReportPeriodResolver.StoreToUtc(to), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cards_without_a_period_pass_no_bounds()
    {
        _user.CompanyId.Returns(3);
        await new GetStockMovementCardsQueryHandler(_repo, _user).Handle(new GetStockMovementCardsQuery(null, null), default);
        await _repo.Received(1).GetCardsAsync(3, null, null, Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_tenant_cannot_list_another_companys_movements()
    {
        _user.IsSuperAdmin.Returns(false);
        _user.CompanyId.Returns(1);
        _repo.SearchByCompanyAsync(1, Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<CancellationToken>()).Returns(new List<StockMovement>());

        await new SearchStockMovementsQueryHandler(_repo, _user).Handle(new SearchStockMovementsQuery(2, "x"), default);

        await _repo.Received(1).SearchByCompanyAsync(1, "x", null, Arg.Any<CancellationToken>());
        await _repo.DidNotReceive().SearchByCompanyAsync(2, Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_super_admin_picks_the_company()
    {
        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(1);
        _repo.SearchByCompanyAsync(2, Arg.Any<string?>(), Arg.Any<DateTime?>(), Arg.Any<CancellationToken>())
            .Returns(new List<StockMovement> { Movement(StockMovementType.PurchaseIn, StockMovementSourceType.StockPurchase) });

        var result = await new SearchStockMovementsQueryHandler(_repo, _user).Handle(new SearchStockMovementsQuery(2, null), default);

        Assert.True(result.Success);
        Assert.Single(result.Data!);
    }

    [Theory]
    [InlineData(StockMovementType.TransferOut, StockMovementSourceType.WarehouseTransfer, "Transfer out", "Warehouse transfer")]
    [InlineData(StockMovementType.TransferIn, StockMovementSourceType.WarehouseTransfer, "Transfer in", "Warehouse transfer")]
    [InlineData(StockMovementType.StockEntryIn, StockMovementSourceType.StockEntryDocument, "Stock entry (in)", "Stock entry document")]
    [InlineData(StockMovementType.PurchaseIn, StockMovementSourceType.StockPurchase, "Purchase (in)", "Stock purchase")]
    [InlineData(StockMovementType.PurchaseReversalOut, StockMovementSourceType.StockPurchase, "Purchase cancelled (out)", "Stock purchase")]
    public void Row_labels_are_readable(StockMovementType type, StockMovementSourceType source, string typeLabel, string sourceLabel)
    {
        var row = StockMovementListItemMapper.ToResponse(Movement(type, source));
        Assert.Equal(typeLabel, row.MovementType);
        Assert.Equal(sourceLabel, row.SourceType);
        Assert.Equal("Flour", row.StockItemName);
        Assert.Equal("Main", row.WarehouseName);
        Assert.Equal("Bar", row.ToWarehouseName);
        Assert.Null(row.FromWarehouseName);
    }
}
