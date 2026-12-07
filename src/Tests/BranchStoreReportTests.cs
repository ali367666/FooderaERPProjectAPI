using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.StoreMode.Access;
using Application.StoreMode.Reports.Queries.GetStoreProductRating;
using Application.StoreMode.Reports.Queries.GetStoreSalesReport;
using Application.StoreMode.Reports.Queries.GetStoreStockReport;
using Application.StoreMode.Reports.Queries.GetStoreStockSummary;
using Application.StoreMode.Sales.Queries.SearchStoreSales;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Tests;

/// <summary>The branch picked at the top of the dashboard narrows the store reports to that branch.</summary>
public class BranchStoreReportTests
{
    private const int Company = 1;
    private static readonly DateTime Noon = new(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Day = new(2026, 11, 15);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public BranchStoreReportTests()
    {
        _user.UserId.Returns(7);
        _user.CompanyId.Returns(Company);

        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = Company, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = Company, Name = "Sahil" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = Company, RestaurantId = 1, Name = "Mərkəz anbarı" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 2, CompanyId = Company, RestaurantId = 2, Name = "Sahil anbarı" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 3, CompanyId = Company, RestaurantId = null, Name = "Ümumi anbar" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 1, CompanyId = Company, RestaurantId = 1, WarehouseId = 1, Name = "K1" });
        _db.StoreCashRegisters.Add(new StoreCashRegister { Id = 2, CompanyId = Company, RestaurantId = 2, WarehouseId = 2, Name = "K2" });
        _db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = Company, Name = "Süd", AverageCost = 1m, Unit = UnitOfMeasure.Piece });
        _db.StoreProducts.Add(new StoreProduct { Id = 2, CompanyId = Company, Name = "Çörək", AverageCost = 1m, Unit = UnitOfMeasure.Piece });
        Sale(1, branch: 1, product: 1);
        Sale(2, branch: 2, product: 2);
        foreach (var warehouse in new[] { 1, 2, 3 })
        {
            _db.StoreStockBalances.Add(new StoreStockBalance { CompanyId = Company, WarehouseId = warehouse, StoreProductId = 1, Quantity = warehouse * 10 });
            _db.StoreStockMovements.Add(new StoreStockMovement { CompanyId = Company, WarehouseId = warehouse, StoreProductId = 1, Type = StoreStockMovementType.Purchase, Quantity = warehouse, UnitCost = 1m, CreatedAtUtc = Noon });
        }
        _db.SaveChanges();
    }

    private void Sale(int id, int branch, int product)
    {
        var sale = new StoreSale
        {
            Id = id, CompanyId = Company, DocumentNo = $"S-{id}", RestaurantId = branch, WarehouseId = branch, StoreCashRegisterId = branch, StoreCashShiftId = branch,
            Status = StoreSaleStatus.Completed, Total = id * 10m, SubTotal = id * 10m, CreatedAtUtc = Noon, CreatedByUserId = 7,
        };
        sale.Lines.Add(new StoreSaleLine { StoreProductId = product, ProductName = $"P{product}", Quantity = 1, UnitPrice = id * 10m, LineTotal = id * 10m, UnitCost = 1m });
        _db.StoreSales.Add(sale);
    }

    private StoreAccessService Access() => new(new StoreAccessRepository(_db), _user);

    [Fact]
    public async Task Sales_reports_and_the_receipt_list_show_only_the_picked_branch()
    {
        var rating = new GetStoreProductRatingQueryHandler(new StoreReportRepository(_db), _user, Access());
        var receipts = new SearchStoreSalesQueryHandler(Access(), new StoreRepository(_db), _user);

        Assert.Equal(2, (await rating.Handle(new GetStoreProductRatingQuery(Day, Day, false, 10), default)).Rows.Count);
        Assert.Equal(2, Assert.Single((await rating.Handle(new GetStoreProductRatingQuery(Day, Day, false, 10, 2), default)).Rows).ProductId);
        var page = await receipts.Handle(new SearchStoreSalesQuery(null, null, null, null, null, 1, 50, 2), default);
        Assert.Equal("S-2", Assert.Single(page.Items).DocumentNo);
    }

    [Fact]
    public async Task Stock_reports_show_the_branchs_warehouses_and_the_shared_one()
    {
        var reports = new StoreReportRepository(_db);

        var stock = await new GetStoreStockReportQueryHandler(reports, new StoreRepository(_db), _user, Access())
            .Handle(new GetStoreStockReportQuery(Day, Day, null, null, 1), default);
        var summary = await new GetStoreStockSummaryQueryHandler(reports, _user, Access())
            .Handle(new GetStoreStockSummaryQuery(Day, Day, null, null, 1), default);

        Assert.Equal(new[] { 1, 3 }, stock.Rows.Select(r => r.WarehouseId).OrderBy(x => x).ToArray());
        Assert.Equal(4m, stock.MovementsByType.Single().Quantity);   // 1 + 3, not the other branch's 2
        Assert.Equal(new[] { 1, 3 }, summary.Warehouses.Select(w => w.WarehouseId).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task A_product_sold_only_elsewhere_counts_as_unsold_in_the_picked_branch()
    {
        var sales = new GetStoreSalesReportQueryHandler(new StoreReportRepository(_db), new StoreRepository(_db), _user, Access());

        var report = await sales.Handle(new GetStoreSalesReportQuery(Day, Day, 2, null, null, null, null, true), default);

        var unsold = Assert.Single(report.Unsold);
        Assert.Equal(("Süd", 50m), (unsold.ProductName, unsold.Stock));   // 20 in the branch + 30 shared
    }

    [Fact]
    public async Task A_user_limited_to_one_branch_cannot_pick_another()
    {
        _db.StoreUserBranches.Add(new StoreUserBranch { CompanyId = Company, UserId = 7, RestaurantId = 1 });
        _db.SaveChanges();
        var rating = new GetStoreProductRatingQueryHandler(new StoreReportRepository(_db), _user, Access());

        await Assert.ThrowsAsync<BadRequestException>(() => rating.Handle(new GetStoreProductRatingQuery(Day, Day, false, 10, 2), default));
    }
}
