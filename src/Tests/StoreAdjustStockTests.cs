using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Stock.Commands.AdjustStoreStock;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>Manual stock adjustments: increase, decrease, waste, internal use, serial goods (EF InMemory, real handler).</summary>
public class StoreAdjustStockTests
{
    private const int Company = 1, Warehouse = 1, Product = 1, SerialProduct = 2;

    private readonly AppDbContext _db;
    private readonly AdjustStoreStockCommandHandler _handler;

    public StoreAdjustStockTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        _db = new InMemoryAppDbContext(options);

        var user = Substitute.For<ICurrentUserService>();
        user.UserId.Returns(7);
        user.CompanyId.Returns(Company);
        _handler = new AdjustStoreStockCommandHandler(new StoreRepository(_db), user);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Filial" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 2, Name = "Başqa" });
        _db.Warehouses.Add(new Warehouse { Id = Warehouse, CompanyId = Company, RestaurantId = 1, Name = "A" });
        _db.Warehouses.Add(new Warehouse { Id = 2, CompanyId = 2, RestaurantId = 2, Name = "Foreign" });
        _db.StoreProducts.Add(new StoreProduct { Id = Product, CompanyId = Company, Name = "Süd", SalePrice = 2m, AverageCost = 1m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = SerialProduct, CompanyId = Company, Name = "Telefon", SalePrice = 500m, AverageCost = 300m, Unit = UnitOfMeasure.Piece, TracksSerial = true });
        _db.StoreProducts.Add(new StoreProduct { Id = 3, CompanyId = 2, Name = "Foreign", SalePrice = 1m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 4, CompanyId = Company, Name = "Kartof", SalePrice = 1m, AverageCost = 0.5m, Unit = UnitOfMeasure.Kg });
        _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = Warehouse, StoreProductId = Product, Quantity = 10 });
        _db.SaveChanges();
    }

    private decimal Stock(int product = Product) =>
        _db.StoreStockBalances.AsNoTracking().Where(b => b.StoreProductId == product && b.WarehouseId == Warehouse).Select(b => b.Quantity).FirstOrDefault();

    private Task<Application.StoreMode.Dtos.Response.StoreStockBalanceResponse> Adjust(
        StoreStockMovementType type, decimal quantity, string? reason = "count", int product = Product, int warehouse = Warehouse,
        decimal? cost = null, params string[] serials)
        => _handler.Handle(new AdjustStoreStockCommand(new AdjustStoreStockRequest
        {
            WarehouseId = warehouse, ProductId = product, Type = type, Quantity = quantity, Reason = reason!, UnitCost = cost,
            SerialNumbers = serials.ToList(),
        }), default);

    [Fact]
    public async Task An_increase_adds_stock_and_records_the_movement()
    {
        var r = await Adjust(StoreStockMovementType.AdjustmentIncrease, 5);

        Assert.Equal(15m, r.Quantity);
        var m = _db.StoreStockMovements.AsNoTracking().Single();
        Assert.Equal((5m, 10m, 15m, "count"), (m.Quantity, m.BalanceBefore, m.BalanceAfter, m.Reason));
    }

    [Theory]
    [InlineData(StoreStockMovementType.AdjustmentDecrease)]
    [InlineData(StoreStockMovementType.Waste)]
    [InlineData(StoreStockMovementType.InternalUse)]
    public async Task Decrease_waste_and_internal_use_take_stock_out(StoreStockMovementType type)
    {
        var r = await Adjust(type, 4);

        Assert.Equal(6m, r.Quantity);
        Assert.Equal((type, -4m), (_db.StoreStockMovements.AsNoTracking().Single().Type, _db.StoreStockMovements.AsNoTracking().Single().Quantity));
    }

    [Fact]
    public async Task An_increase_with_a_cost_moves_the_weighted_average_cost()
    {
        var r = await Adjust(StoreStockMovementType.AdjustmentIncrease, 10, cost: 3m);   // 10 @1 + 10 @3 => 2

        Assert.Equal(2m, r.AverageCost);
        Assert.Equal(40m, r.Value);
    }

    [Fact]
    public async Task Taking_out_more_than_there_is_is_refused_unless_negative_stock_is_allowed()
    {
        var ex = await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.Waste, 11));
        Assert.Contains("kifayət qədər yoxdur", ex.Message);
        Assert.Equal(10m, Stock());
        Assert.Empty(_db.StoreStockMovements.AsNoTracking());

        _db.StoreSettings.Add(new StoreSettings { CompanyId = Company, AllowNegativeStock = true });
        _db.SaveChanges();

        var r = await Adjust(StoreStockMovementType.Waste, 11);
        Assert.Equal(-1m, r.Quantity);
    }

    [Fact]
    public async Task Bad_type_quantity_reason_cost_and_fractions_are_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.Sale, 1));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.Waste, 0));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.Waste, -1));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.Waste, 1, reason: " "));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 1, cost: -1m));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 1.5m));   // piece goods

        var weighed = await Adjust(StoreStockMovementType.AdjustmentIncrease, 1.5m, product: 4);                     // kilograms may be fractional
        Assert.Equal(1.5m, weighed.Quantity);
        Assert.Equal(10m, Stock());
    }

    [Fact]
    public async Task A_warehouse_or_product_of_another_company_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 1, warehouse: 2));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 1, product: 3));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 1, product: 99));
        Assert.Empty(_db.StoreStockMovements.AsNoTracking());
    }

    [Fact]
    public async Task Serial_goods_need_exactly_one_distinct_number_per_unit_and_plain_goods_take_none()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 2, product: SerialProduct, serials: "A1"));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 2, product: SerialProduct, serials: new[] { "A1", "A1" }));
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 1, serials: "X"));
        Assert.Empty(_db.StoreSerialUnits.AsNoTracking());
    }

    [Fact]
    public async Task Added_serial_units_are_in_stock_and_a_duplicate_number_is_refused()
    {
        await Adjust(StoreStockMovementType.AdjustmentIncrease, 2, product: SerialProduct, serials: new[] { "A1", "A2" });

        Assert.Equal(2m, Stock(SerialProduct));
        Assert.Equal(2, _db.StoreSerialUnits.AsNoTracking().Count(u => u.Status == StoreSerialStatus.InStock && u.WarehouseId == Warehouse));

        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.AdjustmentIncrease, 1, product: SerialProduct, serials: "A2"));
        Assert.Equal(2, _db.StoreSerialUnits.AsNoTracking().Count());
    }

    [Fact]
    public async Task Writing_off_a_serial_unit_marks_it_written_off_and_an_unknown_one_is_refused()
    {
        await Adjust(StoreStockMovementType.AdjustmentIncrease, 2, product: SerialProduct, serials: new[] { "A1", "A2" });

        await Adjust(StoreStockMovementType.Waste, 1, product: SerialProduct, serials: "A1");

        Assert.Equal(1m, Stock(SerialProduct));
        var unit = _db.StoreSerialUnits.AsNoTracking().Single(u => u.SerialNumber == "A1");
        Assert.Equal((StoreSerialStatus.WrittenOff, null), (unit.Status, unit.WarehouseId));

        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.Waste, 1, product: SerialProduct, serials: "A1"));   // already out
        await Assert.ThrowsAsync<BadRequestException>(() => Adjust(StoreStockMovementType.Waste, 1, product: SerialProduct, serials: "ZZ"));
        Assert.Equal(1m, Stock(SerialProduct));
    }
}
