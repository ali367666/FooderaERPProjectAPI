using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Access;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade;
using Application.StoreMode.Trade.Commands.CancelStorePurchase;
using Application.StoreMode.Trade.Commands.ConfirmStorePurchase;
using Application.StoreMode.Trade.Commands.ReturnStorePurchase;
using Application.StoreMode.Trade.Commands.SaveStorePurchase;
using Application.StoreMode.Trade.Dtos.Request;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using Persistence.UnitOfWork;
using Xunit;

namespace Tests;

/// <summary>Cancelling and returning store purchases on the real handlers and repositories (EF InMemory).</summary>
public class StorePurchaseCancelReturnTests
{
    private const int Company = 1, Product = 1, Supplier = 1, Warehouse = 1;

    private readonly AppDbContext _db;
    private readonly StorePurchasesHandlers _purchases;
    private readonly StoreTradeRepository _trade;

    public StorePurchaseCancelReturnTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _db = new InMemoryAppDbContext(options);

        var user = Substitute.For<ICurrentUserService>();
        user.UserId.Returns(7);
        user.CompanyId.Returns(Company);
        user.HasPermission(Arg.Any<string>()).Returns(true);

        var store = new StoreRepository(_db);
        _trade = new StoreTradeRepository(_db);
        var access = new StoreAccessService(new StoreAccessRepository(_db), user);
        _purchases = new StorePurchasesHandlers(_trade, store, user, new UnitOfWork(_db), new StorePaymentService(_trade, user), access);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = Warehouse, CompanyId = Company, RestaurantId = 1, Name = "A" });
        _db.StoreProducts.Add(new StoreProduct { Id = Product, CompanyId = Company, Name = "Süd", SalePrice = 2m, Unit = UnitOfMeasure.Piece });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = Supplier, CompanyId = Company, Name = "Təchizatçı" });
        _db.SaveChanges();
    }

    private decimal Stock() =>
        _db.StoreStockBalances.AsNoTracking().Where(b => b.WarehouseId == Warehouse && b.StoreProductId == Product).Select(b => b.Quantity).FirstOrDefault();

    private Task<decimal> Debt() => _trade.GetLedgerBalanceAsync(Company, StoreLedgerPartyType.Supplier, Supplier, default);

    private async Task<StorePurchaseResponse> Draft(decimal quantity = 10, decimal unitPrice = 1m)
        => await _purchases.Handle(new SaveStorePurchaseCommand(null, new SaveStorePurchaseRequest
        {
            SupplierId = Supplier,
            WarehouseId = Warehouse,
            Lines = { new SaveStorePurchaseLineRequest { ProductId = Product, Quantity = quantity, UnitPrice = unitPrice } },
        }), default);

    private async Task<StorePurchaseResponse> Confirmed(decimal quantity = 10, decimal unitPrice = 1m, decimal? paid = null)
    {
        var draft = await Draft(quantity, unitPrice);
        return await _purchases.Handle(new ConfirmStorePurchaseCommand(draft.Id, new ConfirmStorePurchaseRequest
        {
            Payment = paid is { } p ? new ConfirmPurchasePayment { Amount = p } : null,
        }), default);
    }

    private Task<StorePurchaseResponse> Cancel(int id, string? reason = "wrong order")
        => _purchases.Handle(new CancelStorePurchaseCommand(id, new CancelStorePurchaseRequest { Reason = reason! }), default);

    private Task<StorePurchaseResponse> Return(int id, int lineId, decimal quantity, string? reason = "damaged")
        => _purchases.Handle(new ReturnStorePurchaseCommand(id, new ReturnStorePurchaseRequest
        {
            Reason = reason!,
            Lines = { new ReturnStorePurchaseLineRequest { PurchaseLineId = lineId, Quantity = quantity } },
        }), default);

    // ---- cancel ----

    [Fact]
    public async Task Cancelling_a_draft_changes_neither_stock_nor_debt()
    {
        var draft = await Draft();

        var r = await Cancel(draft.Id);

        Assert.Equal(StorePurchaseStatus.Cancelled, r.Status);
        Assert.Equal("wrong order", r.CancelReason);
        Assert.Equal(0m, Stock());
        Assert.Equal(0m, await Debt());
    }

    [Fact]
    public async Task Cancelling_a_confirmed_unpaid_purchase_takes_the_goods_and_the_debt_back()
    {
        var p = await Confirmed(10, 1m);
        Assert.Equal((10m, 10m), (Stock(), await Debt()));

        var r = await Cancel(p.Id);

        Assert.Equal(StorePurchaseStatus.Cancelled, r.Status);
        Assert.Equal((0m, 0m), (Stock(), await Debt()));
        Assert.Contains(_db.StoreStockMovements.AsNoTracking(), m => m.DocumentType == "Purchase" && m.Quantity == -10);
    }

    [Fact]
    public async Task A_reason_is_required_and_a_cancelled_or_missing_purchase_cannot_be_cancelled_again()
    {
        var p = await Confirmed();

        await Assert.ThrowsAsync<BadRequestException>(() => Cancel(p.Id, " "));
        await Assert.ThrowsAsync<NotFoundException>(() => Cancel(999));

        await Cancel(p.Id);
        await Assert.ThrowsAsync<BadRequestException>(() => Cancel(p.Id));
        Assert.Equal(0m, Stock());
    }

    [Fact]
    public async Task A_purchase_with_a_payment_cannot_be_cancelled()
    {
        var p = await Confirmed(10, 1m, paid: 4m);

        await Assert.ThrowsAsync<BadRequestException>(() => Cancel(p.Id));

        Assert.Equal((10m, 6m), (Stock(), await Debt()));
        Assert.Equal(StorePurchaseStatus.Confirmed, _db.StorePurchases.AsNoTracking().Single().Status);
    }

    [Fact]
    public async Task A_purchase_whose_goods_were_partly_sold_cannot_be_cancelled()
    {
        var p = await Confirmed(10, 1m);
        var balance = _db.StoreStockBalances.Single(b => b.StoreProductId == Product);
        balance.Quantity = 3;      // seven were sold
        _db.SaveChanges();

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Cancel(p.Id));

        Assert.Contains("kifayət qədər yoxdur", ex.Message);
        Assert.Equal((3m, 10m), (Stock(), await Debt()));
        Assert.Equal(StorePurchaseStatus.Confirmed, _db.StorePurchases.AsNoTracking().Single().Status);
    }

    [Fact]
    public async Task A_purchase_with_goods_returned_to_the_supplier_cannot_be_cancelled()
    {
        var p = await Confirmed(10, 1m);
        await Return(p.Id, p.Lines[0].Id, 2);

        await Assert.ThrowsAsync<BadRequestException>(() => Cancel(p.Id));
    }

    // ---- return ----

    [Fact]
    public async Task A_part_of_the_goods_goes_back_and_the_debt_shrinks_by_its_value()
    {
        var p = await Confirmed(10, 2m);          // 20 owed

        var r = await Return(p.Id, p.Lines[0].Id, 3);

        Assert.Equal((7m, 14m), (Stock(), await Debt()));
        Assert.Equal(6m, r.Returned);
        var ret = Assert.Single(_db.StorePurchaseReturns.AsNoTracking().ToList());
        Assert.Equal((6m, "damaged"), (ret.Total, ret.Reason));
        Assert.StartsWith("PR-", ret.DocumentNo);
        Assert.Contains(_db.StoreStockMovements.AsNoTracking(), m => m.DocumentType == "PurchaseReturn" && m.Quantity == -3 && m.BalanceBefore == 10 && m.BalanceAfter == 7);
    }

    [Fact]
    public async Task The_last_return_takes_exactly_what_is_left_of_the_purchase_value()
    {
        var p = await Confirmed(3, 3.33m);       // 9.99 owed
        var lineId = p.Lines[0].Id;

        await Return(p.Id, lineId, 1);
        await Return(p.Id, lineId, 1);
        await Return(p.Id, lineId, 1);

        Assert.Equal(0m, Stock());
        Assert.Equal(0m, await Debt());           // no stray cents are left on the supplier's account
        Assert.Equal(9.99m, _db.StorePurchaseReturns.AsNoTracking().Sum(x => x.Total));
    }

    [Fact]
    public async Task One_cannot_return_more_than_was_bought_over_several_returns()
    {
        var p = await Confirmed(10, 1m);
        var lineId = p.Lines[0].Id;
        await Return(p.Id, lineId, 7);

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Return(p.Id, lineId, 4));

        Assert.Contains("ən çox 3", ex.Message);
        Assert.Equal(3m, Stock());
    }

    [Fact]
    public async Task A_return_needs_a_reason_lines_a_real_line_and_a_positive_quantity()
    {
        var p = await Confirmed();
        var lineId = p.Lines[0].Id;

        await Assert.ThrowsAsync<BadRequestException>(() => Return(p.Id, lineId, 1, reason: " "));
        await Assert.ThrowsAsync<BadRequestException>(() =>
            _purchases.Handle(new ReturnStorePurchaseCommand(p.Id, new ReturnStorePurchaseRequest { Reason = "x" }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(p.Id, 9999, 1));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(p.Id, lineId, 0));
        await Assert.ThrowsAsync<NotFoundException>(() => Return(999, lineId, 1));

        Assert.Equal(10m, Stock());
        Assert.Empty(_db.StorePurchaseReturns.AsNoTracking());
    }

    [Fact]
    public async Task Only_a_confirmed_purchase_can_have_goods_returned()
    {
        var draft = await Draft();
        var lineId = draft.Lines[0].Id;
        await Assert.ThrowsAsync<BadRequestException>(() => Return(draft.Id, lineId, 1));

        var p = await Confirmed();
        await Cancel(p.Id);
        await Assert.ThrowsAsync<BadRequestException>(() => Return(p.Id, p.Lines[0].Id, 1));
    }

    [Fact]
    public async Task Goods_that_are_no_longer_on_the_shelf_cannot_be_returned()
    {
        var p = await Confirmed(10, 1m);
        _db.StoreStockBalances.Single(b => b.StoreProductId == Product).Quantity = 2;
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => Return(p.Id, p.Lines[0].Id, 5));

        Assert.Equal((2m, 10m), (Stock(), await Debt()));
        Assert.Empty(_db.StorePurchaseReturns.AsNoTracking());
    }
}
