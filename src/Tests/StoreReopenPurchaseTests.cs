using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Access;
using Application.StoreMode.Corrections.Commands.ReopenStorePurchase;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Trade;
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

/// <summary>Reopening a confirmed store purchase for correction (EF InMemory, real handlers).</summary>
public class StoreReopenPurchaseTests
{
    private const int Company = 1, Product = 1, Supplier = 1, Warehouse = 1;

    private readonly AppDbContext _db;
    private readonly StorePurchasesHandlers _purchases;
    private readonly StoreTradeRepository _trade;
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly ReopenStorePurchaseCommandHandler _reopen;

    public StoreReopenPurchaseTests()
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
        var uow = new UnitOfWork(_db);
        var access = new StoreAccessService(new StoreAccessRepository(_db), user);
        _purchases = new StorePurchasesHandlers(_trade, store, user, uow, new StorePaymentService(_trade, user), access);
        _reopen = new ReopenStorePurchaseCommandHandler(_trade, store, user, uow, _settings, access);
        Allow(true);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = Warehouse, CompanyId = Company, RestaurantId = 1, Name = "A" });
        _db.StoreProducts.Add(new StoreProduct { Id = Product, CompanyId = Company, Name = "Süd", SalePrice = 2m, Unit = UnitOfMeasure.Piece });
        _db.StoreSuppliers.Add(new StoreSupplier { Id = Supplier, CompanyId = Company, Name = "Təchizatçı" });
        _db.SaveChanges();
    }

    private void Allow(bool allowed) =>
        _settings.GetByCompanyIdAsync(Company, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = Company, StoreCorrectionsAllowed = allowed });

    private decimal Stock() =>
        _db.StoreStockBalances.AsNoTracking().Where(b => b.WarehouseId == Warehouse && b.StoreProductId == Product).Select(b => b.Quantity).FirstOrDefault();

    private Task<decimal> Debt() => _trade.GetLedgerBalanceAsync(Company, StoreLedgerPartyType.Supplier, Supplier, default);

    private async Task<StorePurchaseResponse> Confirmed(decimal paid = 0m)
    {
        var draft = await _purchases.Handle(new SaveStorePurchaseCommand(null, new SaveStorePurchaseRequest
        {
            SupplierId = Supplier,
            WarehouseId = Warehouse,
            Lines = { new SaveStorePurchaseLineRequest { ProductId = Product, Quantity = 10, UnitPrice = 1m } },
        }), default);
        return await _purchases.Handle(new ConfirmStorePurchaseCommand(draft.Id, new ConfirmStorePurchaseRequest
        {
            Payment = paid > 0 ? new ConfirmPurchasePayment { Amount = paid } : null,
        }), default);
    }

    private Task<StorePurchaseResponse> Reopen(int id, string? reason = "typo")
        => _reopen.Handle(new ReopenStorePurchaseCommand(id, new ReopenStorePurchaseRequest { Reason = reason! }), default);

    [Fact]
    public async Task Reopening_takes_the_goods_and_the_debt_back_and_leaves_a_draft()
    {
        var p = await Confirmed();

        var r = await Reopen(p.Id);

        Assert.Equal(StorePurchaseStatus.Draft, r.Status);
        Assert.Equal((0m, 0m), (Stock(), await Debt()));
        var row = _db.StorePurchases.AsNoTracking().Single();
        Assert.Null(row.ConfirmedAtUtc);
        Assert.Null(row.ConfirmedByUserId);
        Assert.Contains(_db.StoreStockMovements.AsNoTracking(), m => m.DocumentType == "Purchase" && m.Quantity == -10 && m.Reason!.Contains("typo"));
    }

    [Fact]
    public async Task A_reopened_purchase_can_be_confirmed_again_without_doubling_stock_or_debt()
    {
        var p = await Confirmed();
        await Reopen(p.Id);

        await _purchases.Handle(new ConfirmStorePurchaseCommand(p.Id, new ConfirmStorePurchaseRequest()), default);

        Assert.Equal((10m, 10m), (Stock(), await Debt()));
    }

    [Fact]
    public async Task Without_the_super_admins_permission_nothing_is_reopened()
    {
        var p = await Confirmed();
        Allow(false);

        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(p.Id));

        Assert.Equal((10m, 10m), (Stock(), await Debt()));
        Assert.Equal(StorePurchaseStatus.Confirmed, _db.StorePurchases.AsNoTracking().Single().Status);
    }

    [Fact]
    public async Task A_reason_is_required_and_a_missing_or_unconfirmed_purchase_is_refused()
    {
        var p = await Confirmed();
        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(p.Id, " "));
        await Assert.ThrowsAsync<NotFoundException>(() => Reopen(999));

        await Reopen(p.Id);
        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(p.Id));   // already a draft
    }

    [Fact]
    public async Task A_paid_purchase_is_not_reopened()
    {
        var p = await Confirmed(paid: 3m);

        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(p.Id));

        Assert.Equal((10m, 7m), (Stock(), await Debt()));
    }

    [Fact]
    public async Task A_purchase_with_returned_goods_is_not_reopened()
    {
        var p = await Confirmed();
        await _purchases.Handle(new ReturnStorePurchaseCommand(p.Id, new ReturnStorePurchaseRequest
        {
            Reason = "damaged",
            Lines = { new ReturnStorePurchaseLineRequest { PurchaseLineId = p.Lines[0].Id, Quantity = 1 } },
        }), default);

        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(p.Id));
    }

    [Fact]
    public async Task A_purchase_whose_goods_were_partly_sold_is_not_reopened_and_changes_nothing()
    {
        var p = await Confirmed();
        _db.StoreStockBalances.Single(b => b.StoreProductId == Product).Quantity = 4;
        _db.SaveChanges();

        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Reopen(p.Id));

        Assert.Contains("kifayət qədər yoxdur", ex.Message);
        Assert.Equal((4m, 10m), (Stock(), await Debt()));
        Assert.Equal(StorePurchaseStatus.Confirmed, _db.StorePurchases.AsNoTracking().Single().Status);
    }

    [Fact]
    public async Task A_purchase_of_serial_tracked_goods_is_not_reopened()
    {
        var p = await Confirmed();
        _db.StoreProducts.Single().TracksSerial = true;
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => Reopen(p.Id));
    }
}
