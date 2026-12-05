using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StoreMode;
using Application.StoreMode.Access;
using Application.StoreMode.Approvals;
using Application.StoreMode.Customers;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Fiscal;
using Application.StoreMode.Notifications;
using Application.StoreMode.Pricing;
using Application.StoreMode.Returns;
using Application.StoreMode.Returns.Commands.CreateStoreExchange;
using Application.StoreMode.Returns.Commands.CreateStoreReturn;
using Application.StoreMode.Sales;
using Application.StoreMode.Sales.Commands.CreateStoreSale;
using Domain.Constants;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Persistence.UnitOfWork;
using Xunit;

namespace Tests;

/// <summary>Sale returns and exchanges on the real handlers and repositories (EF InMemory).</summary>
public class StoreReturnAndExchangeTests
{
    private const int Company = 1, Warehouse = 1, Register = 1, Product = 1;

    private readonly AppDbContext _db;
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly StoreSalesHandlers _sales;
    private readonly StoreReturnsHandlers _returns;

    public StoreReturnAndExchangeTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _db = new InMemoryAppDbContext(options);

        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);
        _user.HasPermission(Arg.Any<string>()).Returns(true);

        var store = new StoreRepository(_db);
        var trade = new StoreTradeRepository(_db);
        var customers = new StoreCustomerRepository(_db);
        var accessRepo = new StoreAccessRepository(_db);
        var identity = Substitute.For<IIdentityAdminService>();
        var approvals = new StoreApprovalService(_user, identity, store, Substitute.For<IStaffCodeResolver>());
        var access = new StoreAccessService(accessRepo, _user);
        var pricing = new StorePricingService(new StorePricingRepository(_db), accessRepo, _user);
        var fiscal = new StoreFiscalService(Substitute.For<IStoreFiscalDevice>(), store, NullLogger<StoreFiscalService>.Instance);
        var processor = new StoreSaleProcessor(store, customers, trade, _user, approvals, new StoreBonusExpiryService(customers, store), fiscal, access, pricing);
        var notifier = new StoreNotifier(identity, Substitute.For<INotificationService>(), _user, NullLogger<StoreNotifier>.Instance);
        var uow = new UnitOfWork(_db);

        _sales = new StoreSalesHandlers(access, store, _user, uow, processor, approvals, customers, trade, notifier, Substitute.For<ICompanySettingsRepository>());
        _returns = new StoreReturnsHandlers(store, _user, uow, new StoreReturnProcessor(store, customers, trade, _user, approvals, access), processor, access);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = Warehouse, CompanyId = Company, RestaurantId = 1, Name = "Anbar" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = Register, CompanyId = Company, RestaurantId = 1, WarehouseId = Warehouse, Name = "K1" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = Register, RestaurantId = 1, CashierUserId = 7, OpeningCash = 0 });
        _db.StoreProducts.Add(new StoreProduct { Id = Product, CompanyId = Company, Name = "Süd", SalePrice = 2m, AverageCost = 1m, Unit = UnitOfMeasure.Piece });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = Warehouse, StoreProductId = Product, Quantity = 10 });
        _db.SaveChanges();
    }

    private decimal Stock() => _db.StoreStockBalances.AsNoTracking().Single().Quantity;

    private static CreateStoreSaleRequest SaleRequest(decimal quantity, decimal cash, int register = Register)
    {
        var r = new CreateStoreSaleRequest
        {
            OperationId = Guid.NewGuid(),
            StoreCashRegisterId = register,
            Lines = { new CreateStoreSaleLineRequest { ProductId = Product, Quantity = quantity } },
        };
        if (cash > 0) r.Payments.Add(new CreateStoreSalePaymentRequest { Method = StorePaymentMethod.Cash, Amount = cash });
        return r;
    }

    private Task<StoreSaleResponse> Sell(decimal quantity) => _sales.Handle(new CreateStoreSaleCommand(SaleRequest(quantity, quantity * 2m)), default);

    private static CreateStoreReturnRequest ReturnRequest(StoreSaleResponse sale, decimal quantity, StoreReturnCondition condition = StoreReturnCondition.Sellable,
        string? reason = "unwanted", StorePaymentMethod method = StorePaymentMethod.Cash, Guid? operationId = null) => new()
    {
        OperationId = operationId ?? Guid.NewGuid(),
        StoreSaleId = sale.Id,
        Reason = reason!,
        RefundMethod = method,
        Lines = { new CreateStoreReturnLineRequest { SaleLineId = sale.Lines[0].LineId, Quantity = quantity, Condition = condition } },
    };

    private Task<StoreReturnResponse> Return(CreateStoreReturnRequest r) => _returns.Handle(new CreateStoreReturnCommand(r), default);

    // ---- return ----

    [Fact]
    public async Task A_sellable_return_puts_the_goods_back_and_refunds_their_value()
    {
        var sale = await Sell(5);                    // stock 5

        var r = await Return(ReturnRequest(sale, 2));

        Assert.Equal(7m, Stock());
        Assert.Equal((4m, 4m, StorePaymentMethod.Cash), (r.TotalAmount, r.RefundAmount, r.RefundMethod));
        Assert.StartsWith("R-", r.DocumentNo);
        Assert.Contains(_db.StoreStockMovements.AsNoTracking(), m => m.Type == StoreStockMovementType.SaleReturn && m.Quantity == 2);
    }

    [Fact]
    public async Task Waste_goods_come_in_and_go_straight_out_again_and_inspect_goods_do_not_touch_stock()
    {
        var sale = await Sell(5);

        await Return(ReturnRequest(sale, 1, StoreReturnCondition.Waste));
        Assert.Equal(5m, Stock());
        Assert.Contains(_db.StoreStockMovements.AsNoTracking(), m => m.Type == StoreStockMovementType.SaleReturn && m.Quantity == 1);
        Assert.Contains(_db.StoreStockMovements.AsNoTracking(), m => m.Type == StoreStockMovementType.Waste && m.Quantity == -1);

        await Return(ReturnRequest(sale, 1, StoreReturnCondition.Inspect));
        Assert.Equal(5m, Stock());
        Assert.Equal(2, _db.StoreStockMovements.AsNoTracking().Count(m => m.DocumentType == "SaleReturn"));
    }

    [Fact]
    public async Task One_cannot_return_more_than_was_sold_over_several_returns()
    {
        var sale = await Sell(5);
        await Return(ReturnRequest(sale, 4));

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 2)));

        Assert.Contains("ən çox 1", ex.Message);
        Assert.Equal(9m, Stock());
        await Return(ReturnRequest(sale, 1));
        Assert.Equal(10m, Stock());
    }

    [Fact]
    public async Task Returning_the_rest_of_a_line_refunds_exactly_what_is_left_of_its_value()
    {
        var sale = await _sales.Handle(new CreateStoreSaleCommand(new CreateStoreSaleRequest
        {
            OperationId = Guid.NewGuid(),
            StoreCashRegisterId = Register,
            Lines = { new CreateStoreSaleLineRequest { ProductId = Product, Quantity = 3, OverridePrice = 3.33m, PriceChangeReason = "promo" } },
            Payments = { new CreateStoreSalePaymentRequest { Method = StorePaymentMethod.Cash, Amount = 10m } },
        }), default);
        Assert.Equal(9.99m, sale.Total);

        await Return(ReturnRequest(sale, 1));
        await Return(ReturnRequest(sale, 1));
        await Return(ReturnRequest(sale, 1));

        Assert.Equal(9.99m, _db.StoreSaleReturns.AsNoTracking().Sum(x => x.TotalAmount));
    }

    [Fact]
    public async Task Resending_the_same_return_operation_does_not_return_twice()
    {
        var sale = await Sell(5);
        var op = Guid.NewGuid();

        var first = await Return(ReturnRequest(sale, 2, operationId: op));
        var again = await Return(ReturnRequest(sale, 2, operationId: op));

        Assert.Equal(first.Id, again.Id);
        Assert.Single(_db.StoreSaleReturns.AsNoTracking());
        Assert.Equal(7m, Stock());
    }

    [Fact]
    public async Task Bad_requests_are_refused_and_nothing_is_returned()
    {
        var sale = await Sell(5);

        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 1, operationId: Guid.Empty)));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 1, reason: " ")));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 0)));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 1, method: StorePaymentMethod.Debt)));
        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 1, condition: (StoreReturnCondition)99)));

        var noLines = ReturnRequest(sale, 1);
        noLines.Lines.Clear();
        await Assert.ThrowsAsync<BadRequestException>(() => Return(noLines));

        var twice = ReturnRequest(sale, 1);
        twice.Lines.Add(new CreateStoreReturnLineRequest { SaleLineId = sale.Lines[0].LineId, Quantity = 1 });
        await Assert.ThrowsAsync<BadRequestException>(() => Return(twice));

        var foreignLine = ReturnRequest(sale, 1);
        foreignLine.Lines[0].SaleLineId = 9999;
        await Assert.ThrowsAsync<BadRequestException>(() => Return(foreignLine));

        var foreignSale = ReturnRequest(sale, 1);
        foreignSale.StoreSaleId = 999;
        await Assert.ThrowsAsync<BadRequestException>(() => Return(foreignSale));

        Assert.Equal(5m, Stock());
        Assert.Empty(_db.StoreSaleReturns.AsNoTracking());
    }

    [Fact]
    public async Task A_cancelled_sale_cannot_be_returned_and_a_cashier_needs_an_open_shift()
    {
        var sale = await Sell(5);
        _db.StoreCashShifts.Single().Status = StoreShiftStatus.Closed;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 1)));

        _db.StoreCashShifts.Single().Status = StoreShiftStatus.Open;
        _db.StoreSales.Single().Status = StoreSaleStatus.Cancelled;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 1)));
    }

    [Fact]
    public async Task Without_the_return_permission_a_manager_approval_is_required()
    {
        var sale = await Sell(5);
        _user.HasPermission(Arg.Any<string>()).Returns(false);

        await Assert.ThrowsAsync<BadRequestException>(() => Return(ReturnRequest(sale, 1)));

        Assert.Equal(5m, Stock());
    }

    // ---- exchange ----

    private Task<StoreExchangeResponse> Exchange(StoreSaleResponse sale, decimal returnQty, decimal newQty, decimal cash, int register = Register)
        => _returns.Handle(new CreateStoreExchangeCommand(new CreateStoreExchangeRequest
        {
            Return = ReturnRequest(sale, returnQty),
            NewSale = SaleRequest(newQty, cash, register),
        }), default);

    [Fact]
    public async Task An_exchange_for_dearer_goods_uses_the_returned_value_as_payment_and_the_customer_pays_the_difference()
    {
        var sale = await Sell(5);                    // stock 5

        var r = await Exchange(sale, returnQty: 2, newQty: 3, cash: 2m);     // 4 credit + 2 cash = 6

        Assert.Equal(4m, Stock());                   // 5 + 2 back - 3 sold
        Assert.Equal(6m, r.Sale.Total);
        Assert.Equal((0m, r.Sale.Id), (r.Return.RefundAmount, r.Return.ExchangeSaleId));
        Assert.Contains(_db.StoreSalePayments.AsNoTracking(), p => p.Method == StorePaymentMethod.ReturnCredit && p.Amount == 4m);
    }

    [Fact]
    public async Task An_exchange_for_cheaper_goods_refunds_the_rest()
    {
        var sale = await Sell(5);

        var r = await Exchange(sale, returnQty: 2, newQty: 1, cash: 0m);     // 4 credit, 2 spent

        Assert.Equal(2m, r.Return.RefundAmount);
        Assert.Equal(6m, Stock());                   // 5 + 2 - 1
    }

    [Fact]
    public async Task The_returned_goods_count_as_available_for_the_new_sale()
    {
        var sale = await Sell(10);                   // stock 0

        var r = await Exchange(sale, returnQty: 3, newQty: 3, cash: 0m);

        Assert.Equal(0m, Stock());
        Assert.Equal(6m, r.Sale.Total);
    }

    [Fact]
    public async Task An_exchange_needs_both_parts_and_the_same_register_and_a_bad_one_changes_nothing()
    {
        var sale = await Sell(5);

        await Assert.ThrowsAsync<BadRequestException>(() => _returns.Handle(new CreateStoreExchangeCommand(new CreateStoreExchangeRequest { Return = ReturnRequest(sale, 1) }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Exchange(sale, 1, 1, 0m, register: 99));
        await Assert.ThrowsAsync<BadRequestException>(() => Exchange(sale, 1, 50, 100m));     // more than the shelf holds

        Assert.Equal(5m, Stock());
        Assert.Empty(_db.StoreSaleReturns.AsNoTracking());
        Assert.Single(_db.StoreSales.AsNoTracking());
    }

    [Fact]
    public async Task Resending_an_exchange_returns_the_same_documents()
    {
        var sale = await Sell(5);
        var request = new CreateStoreExchangeRequest { Return = ReturnRequest(sale, 2), NewSale = SaleRequest(3, 2m) };

        var first = await _returns.Handle(new CreateStoreExchangeCommand(request), default);
        var again = await _returns.Handle(new CreateStoreExchangeCommand(request), default);

        Assert.Equal((first.Return.Id, first.Sale.Id), (again.Return.Id, again.Sale.Id));
        Assert.Equal(4m, Stock());
        Assert.Equal(2, _db.StoreSales.AsNoTracking().Count());
    }
}
