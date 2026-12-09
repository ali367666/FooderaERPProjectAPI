using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.StoreMode.Access;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using Application.StoreMode.Notifications;
using Application.StoreMode.WarehouseOps.Commands.CancelStoreInventory;
using Application.StoreMode.WarehouseOps.Commands.ConfirmStoreInventory;
using Application.StoreMode.WarehouseOps.Commands.SaveStoreInventoryCounts;
using Application.StoreMode.WarehouseOps.Commands.StartStoreInventory;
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

/// <summary>Stock counts: start, enter counts, confirm into adjustments, cancel (EF InMemory, real handlers).</summary>
public class StoreInventoryTests
{
    private const int Company = 1, Warehouse = 1, Milk = 1, Bread = 2;

    private readonly AppDbContext _db;
    private readonly StartStoreInventoryCommandHandler _start;
    private readonly SaveStoreInventoryCountsCommandHandler _save;
    private readonly ConfirmStoreInventoryCommandHandler _confirm;
    private readonly CancelStoreInventoryCommandHandler _cancel;

    public StoreInventoryTests()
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
        var ops = new StoreWarehouseOpsRepository(_db);
        var access = new StoreAccessService(new StoreAccessRepository(_db), user);
        var notifier = new StoreNotifier(Substitute.For<IIdentityAdminService>(), Substitute.For<INotificationService>(), user, NullLogger<StoreNotifier>.Instance);
        _start = new StartStoreInventoryCommandHandler(ops, store, user, access);
        _save = new SaveStoreInventoryCountsCommandHandler(ops, store, user, access);
        _confirm = new ConfirmStoreInventoryCommandHandler(ops, store, user, new UnitOfWork(_db), notifier, access);
        _cancel = new CancelStoreInventoryCommandHandler(ops, store, user, access);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Warehouses.Add(new Warehouse { Id = Warehouse, CompanyId = Company, RestaurantId = 1, Name = "A" });
        _db.Warehouses.Add(new Warehouse { Id = 2, CompanyId = 2, Name = "Foreign" });
        _db.StoreCategories.Add(new StoreCategory { Id = 1, CompanyId = Company, Name = "Süd" });
        _db.StoreProducts.Add(new StoreProduct { Id = Milk, CompanyId = Company, Name = "Süd", SalePrice = 2m, AverageCost = 1m, Unit = UnitOfMeasure.Piece, CategoryId = 1 });
        _db.StoreProducts.Add(new StoreProduct { Id = Bread, CompanyId = Company, Name = "Çörək", SalePrice = 1m, AverageCost = 0.5m, Unit = UnitOfMeasure.Piece });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = Warehouse, StoreProductId = Milk, Quantity = 10 });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = Warehouse, StoreProductId = Bread, Quantity = 20 });
        _db.SaveChanges();
    }

    private decimal Stock(int product) =>
        _db.StoreStockBalances.AsNoTracking().Single(b => b.StoreProductId == product && b.WarehouseId == Warehouse).Quantity;

    private Task<StoreInventoryResponse> Start(int? category = null, int warehouse = Warehouse)
        => _start.Handle(new StartStoreInventoryCommand(new StartStoreInventoryRequest { WarehouseId = warehouse, CategoryId = category }), default);

    private Task<StoreInventoryResponse> Count(StoreInventoryResponse inv, params (string product, decimal? counted, string? reason)[] counts)
        => _save.Handle(new SaveStoreInventoryCountsCommand(inv.Id, new SaveStoreInventoryCountsRequest
        {
            Lines = counts.Select(c => new StoreInventoryCountLine
            {
                LineId = inv.Lines.Single(l => l.ProductName == c.product).Id, CountedQuantity = c.counted, Reason = c.reason,
            }).ToList(),
        }), default);

    private Task<StoreInventoryResponse> Confirm(int id) => _confirm.Handle(new ConfirmStoreInventoryCommand(id), default);

    [Fact]
    public async Task Starting_freezes_what_the_system_expects_for_every_product_in_the_warehouse()
    {
        var inv = await Start();

        Assert.Equal(StoreInventoryStatus.Draft, inv.Status);
        Assert.StartsWith("INV-", inv.DocumentNo);
        Assert.Equal((10m, 20m), (inv.Lines.Single(l => l.ProductName == "Süd").ExpectedQuantity, inv.Lines.Single(l => l.ProductName == "Çörək").ExpectedQuantity));
    }

    [Fact]
    public async Task A_category_count_covers_only_that_category()
    {
        var inv = await Start(category: 1);

        Assert.Equal("Süd", Assert.Single(inv.Lines).ProductName);
    }

    [Fact]
    public async Task Starting_is_refused_for_a_foreign_warehouse_a_missing_category_an_open_count_or_an_empty_warehouse()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Start(warehouse: 2));
        await Assert.ThrowsAsync<BadRequestException>(() => Start(category: 99));

        await Start();
        await Assert.ThrowsAsync<BadRequestException>(() => Start());

        _db.StoreStockBalances.RemoveRange(_db.StoreStockBalances);
        _db.StoreInventories.RemoveRange(_db.StoreInventories);
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Start());
    }

    [Fact]
    public async Task Counts_are_saved_and_a_cleared_count_is_left_unchanged_on_confirmation()
    {
        var inv = await Start();

        var r = await Count(inv, ("Süd", 8m, " broken "), ("Çörək", null, null));

        var milk = r.Lines.Single(l => l.ProductName == "Süd");
        Assert.Equal((8m, -2m, "broken"), (milk.CountedQuantity, milk.Difference, milk.Reason));
        Assert.Equal(1, r.CountedCount);
    }

    [Fact]
    public async Task A_negative_fractional_or_foreign_line_count_is_refused()
    {
        var inv = await Start();

        await Assert.ThrowsAsync<BadRequestException>(() => Count(inv, ("Süd", -1m, "x")));
        await Assert.ThrowsAsync<BadRequestException>(() => Count(inv, ("Süd", 1.5m, "x")));
        await Assert.ThrowsAsync<BadRequestException>(() => _save.Handle(new SaveStoreInventoryCountsCommand(inv.Id, new SaveStoreInventoryCountsRequest
        {
            Lines = { new StoreInventoryCountLine { LineId = 9999, CountedQuantity = 1 } },
        }), default));
        await Assert.ThrowsAsync<NotFoundException>(() => _save.Handle(new SaveStoreInventoryCountsCommand(999, new SaveStoreInventoryCountsRequest()), default));
    }

    [Fact]
    public async Task Confirming_turns_the_differences_into_adjustments_and_leaves_equal_counts_alone()
    {
        var inv = await Start();
        await Count(inv, ("Süd", 8m, "broken"), ("Çörək", 20m, null));

        var r = await Confirm(inv.Id);

        Assert.Equal(StoreInventoryStatus.Confirmed, r.Status);
        Assert.Equal((8m, 20m), (Stock(Milk), Stock(Bread)));
        var m = _db.StoreStockMovements.AsNoTracking().Single();
        Assert.Equal((StoreStockMovementType.AdjustmentDecrease, -2m, 10m, 8m, "broken", "Inventory"),
            (m.Type, m.Quantity, m.BalanceBefore, m.BalanceAfter, m.Reason, m.DocumentType));
        Assert.Equal(1, r.DifferenceCount);
        Assert.Equal(-2m, r.ShortageValue);
    }

    [Fact]
    public async Task A_surplus_adds_stock_and_uncounted_products_are_not_touched()
    {
        var inv = await Start();
        await Count(inv, ("Çörək", 25m, "found a box"));

        await Confirm(inv.Id);

        Assert.Equal((10m, 25m), (Stock(Milk), Stock(Bread)));
        Assert.Equal(StoreStockMovementType.AdjustmentIncrease, _db.StoreStockMovements.AsNoTracking().Single().Type);
    }

    [Fact]
    public async Task The_difference_is_applied_to_the_current_stock_not_the_frozen_one()
    {
        var inv = await Start();
        await Count(inv, ("Süd", 8m, "broken"));
        _db.StoreStockBalances.Single(b => b.StoreProductId == Milk).Quantity = 6;   // four were sold during the count
        _db.SaveChanges();

        await Confirm(inv.Id);

        Assert.Equal(4m, Stock(Milk));
    }

    [Fact]
    public async Task Confirming_needs_a_counted_line_and_a_reason_for_every_difference_and_changes_nothing_otherwise()
    {
        var inv = await Start();
        await Assert.ThrowsAsync<BadRequestException>(() => Confirm(inv.Id));

        await Count(inv, ("Süd", 8m, null));
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Confirm(inv.Id));
        Assert.Contains("səbəbi", ex.Message);

        Assert.Equal(10m, Stock(Milk));
        Assert.Empty(_db.StoreStockMovements.AsNoTracking());
        Assert.Equal(StoreInventoryStatus.Draft, _db.StoreInventories.AsNoTracking().Single().Status);
        await Assert.ThrowsAsync<NotFoundException>(() => Confirm(999));
    }

    [Fact]
    public async Task A_confirmed_count_cannot_be_confirmed_changed_or_cancelled_again_and_a_new_one_can_start()
    {
        var inv = await Start();
        await Count(inv, ("Süd", 8m, "broken"));
        await Confirm(inv.Id);

        await Assert.ThrowsAsync<BadRequestException>(() => Confirm(inv.Id));
        await Assert.ThrowsAsync<BadRequestException>(() => Count(inv, ("Süd", 1m, "x")));
        await Assert.ThrowsAsync<BadRequestException>(() => _cancel.Handle(new CancelStoreInventoryCommand(inv.Id), default));
        Assert.Equal(8m, Stock(Milk));

        Assert.Equal(StoreInventoryStatus.Draft, (await Start()).Status);
    }

    [Fact]
    public async Task Cancelling_an_open_count_changes_no_stock_and_frees_the_warehouse_for_a_new_count()
    {
        var inv = await Start();
        await Count(inv, ("Süd", 8m, "broken"));

        var r = await _cancel.Handle(new CancelStoreInventoryCommand(inv.Id), default);

        Assert.Equal(StoreInventoryStatus.Cancelled, r.Status);
        Assert.Equal(10m, Stock(Milk));
        await Assert.ThrowsAsync<BadRequestException>(() => Confirm(inv.Id));
        await Assert.ThrowsAsync<BadRequestException>(() => _cancel.Handle(new CancelStoreInventoryCommand(inv.Id), default));
        await Assert.ThrowsAsync<NotFoundException>(() => _cancel.Handle(new CancelStoreInventoryCommand(999), default));
        await Start();
    }
}
