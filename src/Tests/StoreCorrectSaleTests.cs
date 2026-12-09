using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StoreMode;
using Application.StoreMode.Access;
using Application.StoreMode.Approvals;
using Application.StoreMode.Corrections.Commands.CorrectStoreSale;
using Application.StoreMode.Customers;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Fiscal;
using Application.StoreMode.Notifications;
using Application.StoreMode.Pricing;
using Application.StoreMode.Sales;
using Application.StoreMode.Sales.Commands.CreateStoreSale;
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

/// <summary>Correcting a posted store sale in place (EF InMemory, real handlers).</summary>
public class StoreCorrectSaleTests
{
    private const int Company = 1, Warehouse = 1, Register = 1, Product = 1;

    private readonly AppDbContext _db;
    private readonly StoreSalesHandlers _sales;
    private readonly CorrectStoreSaleCommandHandler _correct;
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();

    public StoreCorrectSaleTests()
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
        var trade = new StoreTradeRepository(_db);
        var customers = new StoreCustomerRepository(_db);
        var accessRepo = new StoreAccessRepository(_db);
        var identity = Substitute.For<IIdentityAdminService>();
        var approvals = new StoreApprovalService(user, identity, store, Substitute.For<IStaffCodeResolver>());
        var access = new StoreAccessService(accessRepo, user);
        var pricing = new StorePricingService(new StorePricingRepository(_db), accessRepo, user);
        var fiscal = new StoreFiscalService(Substitute.For<IStoreFiscalDevice>(), store, NullLogger<StoreFiscalService>.Instance);
        var processor = new StoreSaleProcessor(store, customers, trade, user, approvals, new StoreBonusExpiryService(customers, store), fiscal, access, pricing);
        var notifier = new StoreNotifier(identity, Substitute.For<INotificationService>(), user, NullLogger<StoreNotifier>.Instance);
        var uow = new UnitOfWork(_db);

        _sales = new StoreSalesHandlers(access, store, user, uow, processor, approvals, customers, trade, notifier, Substitute.For<ICompanySettingsRepository>());
        _correct = new CorrectStoreSaleCommandHandler(store, user, uow, processor, _settings, access);
        _settings.GetByCompanyIdAsync(Company, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = Company, StoreCorrectionsAllowed = true });

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = Warehouse, CompanyId = Company, RestaurantId = 1, Name = "Anbar" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = Register, CompanyId = Company, RestaurantId = 1, WarehouseId = Warehouse, Name = "K1" });
        _db.StoreCashShifts.Add(new StoreCashShift { Id = 1, CompanyId = Company, StoreCashRegisterId = Register, RestaurantId = 1, CashierUserId = 7, OpeningCash = 0 });
        _db.StoreProducts.Add(new StoreProduct { Id = Product, CompanyId = Company, Name = "Süd", SalePrice = 2m, AverageCost = 1m, Unit = UnitOfMeasure.Piece });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = Warehouse, StoreProductId = Product, Quantity = 10 });
        _db.SaveChanges();
    }

    private decimal Stock() => _db.StoreStockBalances.AsNoTracking().Single().Quantity;

    private Task<StoreSaleResponse> Sell(decimal quantity) => _sales.Handle(new CreateStoreSaleCommand(new CreateStoreSaleRequest
    {
        OperationId = Guid.NewGuid(),
        StoreCashRegisterId = Register,
        Lines = { new CreateStoreSaleLineRequest { ProductId = Product, Quantity = quantity } },
        Payments = { new CreateStoreSalePaymentRequest { Method = StorePaymentMethod.Cash, Amount = quantity * 2m } },
    }), default);

    private static CorrectStoreSaleRequest Fix(StoreSaleResponse sale, decimal quantity, decimal price, decimal cash, decimal card = 0m, string? reason = "wrong count")
    {
        var r = new CorrectStoreSaleRequest
        {
            Reason = reason!,
            Lines = { new CorrectStoreSaleLineRequest { LineId = sale.Lines[0].LineId, Quantity = quantity, UnitPrice = price } },
        };
        if (cash > 0) r.Payments.Add(new CreateStoreSalePaymentRequest { Method = StorePaymentMethod.Cash, Amount = cash });
        if (card > 0) r.Payments.Add(new CreateStoreSalePaymentRequest { Method = StorePaymentMethod.Card, Amount = card });
        return r;
    }

    private Task<StoreSaleResponse> Correct(int id, CorrectStoreSaleRequest r) => _correct.Handle(new CorrectStoreSaleCommand(id, r), default);

    [Fact]
    public async Task Selling_fewer_puts_the_difference_back_and_recalculates_the_total_and_payment()
    {
        var sale = await Sell(5);                       // stock 5, total 10

        var r = await Correct(sale.Id, Fix(sale, 3, 2m, cash: 6m));

        Assert.Equal(7m, Stock());
        Assert.Equal((6m, 6m, 0m), (r.Total, r.PaidTotal, r.ChangeAmount));
        Assert.Contains("wrong count", r.Note);
        Assert.Contains(_db.StoreStockMovements.AsNoTracking(), m => m.Type == StoreStockMovementType.SaleCancel && m.Quantity == 2);
    }

    [Fact]
    public async Task Selling_more_takes_the_difference_out_of_stock_and_a_change_price_is_recorded()
    {
        var sale = await Sell(2);

        var r = await Correct(sale.Id, Fix(sale, 4, 3m, cash: 20m));

        Assert.Equal(6m, Stock());
        Assert.Equal((12m, 20m, 8m), (r.Total, r.PaidTotal, r.ChangeAmount));
        Assert.StartsWith("Düzəliş", _db.StoreSaleLines.AsNoTracking().Single().PriceChangeReason);
    }

    [Fact]
    public async Task Selling_more_than_is_left_is_refused_and_changes_nothing()
    {
        var sale = await Sell(5);

        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 11, 2m, cash: 22m)));

        Assert.Equal(5m, Stock());
        Assert.Equal(10m, _db.StoreSales.AsNoTracking().Single().Total);
    }

    [Fact]
    public async Task Payments_must_cover_the_total_and_card_must_not_exceed_it()
    {
        var sale = await Sell(5);

        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 5, 2m, cash: 5m)));
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 5, 2m, cash: 0m, card: 11m)));

        var ok = await Correct(sale.Id, Fix(sale, 5, 2m, cash: 4m, card: 6m));
        Assert.Equal(10m, ok.PaidTotal);
    }

    [Fact]
    public async Task Removing_every_line_or_giving_a_negative_value_is_refused()
    {
        var sale = await Sell(5);

        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 0, 2m, cash: 0m)));
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, -1, 2m, cash: 10m)));
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 5, -2m, cash: 10m)));
        Assert.Equal(5m, Stock());
    }

    [Fact]
    public async Task A_line_of_another_sale_or_a_repeated_line_is_refused()
    {
        var sale = await Sell(5);
        var line = sale.Lines[0].LineId;

        var foreign = Fix(sale, 5, 2m, cash: 10m);
        foreign.Lines[0].LineId = 9999;
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, foreign));

        var twice = Fix(sale, 5, 2m, cash: 10m);
        twice.Lines.Add(new CorrectStoreSaleLineRequest { LineId = line, Quantity = 1, UnitPrice = 2m });
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, twice));
    }

    [Fact]
    public async Task Without_permission_or_reason_or_for_a_missing_sale_nothing_changes()
    {
        var sale = await Sell(5);

        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 3, 2m, cash: 6m, reason: " ")));
        await Assert.ThrowsAsync<NotFoundException>(() => Correct(999, Fix(sale, 3, 2m, cash: 6m)));

        _settings.GetByCompanyIdAsync(Company, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = Company, StoreCorrectionsAllowed = false });
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 3, 2m, cash: 6m)));

        Assert.Equal(5m, Stock());
    }

    [Fact]
    public async Task A_closed_shift_a_cancelled_sale_or_a_fiscal_receipt_blocks_the_correction()
    {
        var sale = await Sell(5);
        var row = _db.StoreSales.Single();

        row.FiscalStatus = StoreFiscalStatus.Confirmed;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 3, 2m, cash: 6m)));

        row.FiscalStatus = StoreFiscalStatus.NotRequired;
        _db.StoreCashShifts.Single().Status = StoreShiftStatus.Closed;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 3, 2m, cash: 6m)));

        row.Status = StoreSaleStatus.Cancelled;
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 3, 2m, cash: 6m)));
        Assert.Equal(5m, Stock());
    }

    [Fact]
    public async Task A_sale_with_a_customer_or_a_debt_is_not_corrected()
    {
        var sale = await Sell(5);
        _db.StoreSales.Single().DebtAmount = 1m;
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => Correct(sale.Id, Fix(sale, 3, 2m, cash: 6m)));
    }
}
