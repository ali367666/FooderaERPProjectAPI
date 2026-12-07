using Application.Analytics.Dtos;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>The sales report and the receipt list narrowed to one branch of a company, on the InMemory database.</summary>
public class BranchSalesReportTests
{
    private static readonly DateTime From = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime To = new(2026, 11, 2, 0, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public BranchSalesReportTests()
    {
        foreach (var branch in new[] { 1, 2 })
        {
            _db.Restaurants.Add(new Restaurant { Id = branch, CompanyId = 1, Name = $"Filial {branch}" });
            _db.RestaurantTables.Add(new RestaurantTable { Id = branch, CompanyId = 1, RestaurantId = branch, Name = $"Masa {branch}", IsActive = true, Type = Domain.Enums.RestaurantTableType.Masa });
            _db.Employees.Add(new Employee { Id = branch, CompanyId = 1, FirstName = "Ofisiant", LastName = $"{branch}" });
            _db.Orders.Add(new Order
            {
                Id = branch, CompanyId = 1, RestaurantId = branch, TableId = branch, WaiterId = branch, OrderNumber = $"S-{branch}",
                IsPaid = true, PaidAt = From.AddHours(10), OpenedAt = From.AddHours(9), TotalAmount = branch * 10,
            });
        }
        _db.SaveChanges();
    }

    private AnalyticsRepository Repository => new(_db);

    [Theory]
    [InlineData(null, 30, 2)]
    [InlineData(2, 20, 1)]
    public async Task Report_counts_only_the_asked_branch(int? branch, int revenue, int orders)
    {
        var report = await Repository.GetSalesReportAsync(1, From, To, branch, default);
        await Repository.AddSalesInsightsAsync(1, report, TimeSpan.Zero, branch, default);

        Assert.Equal(revenue, report.TotalRevenue);
        Assert.Equal(orders, report.OrderCount);
        Assert.Equal(orders, report.FloorTables.Count);
    }

    [Fact]
    public async Task The_analytics_screen_counts_only_the_asked_branch()
    {
        foreach (var order in _db.Orders) order.PaidAt = DateTime.UtcNow;
        _db.SaveChanges();
        Assert.Equal(30m, (await Repository.GetDashboardAsync(1, default)).TodayRevenue);

        var branch = await Repository.GetDashboardAsync(1, default, 2);

        Assert.Equal(1, branch.TotalActiveTables);
        Assert.Equal(20m, branch.TodayRevenue);
        Assert.Equal(2, Assert.Single(branch.WaiterPerformance).WaiterId);
        Assert.Equal(2, Assert.Single(branch.RestaurantRevenue).RestaurantId);
    }

    [Fact]
    public async Task Food_cost_uses_the_branchs_purchase_price_and_the_company_price_for_what_it_never_bought()
    {
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "A1" });
        _db.Warehouses.Add(new Domain.Entities.Warehouse { Id = 2, CompanyId = 1, RestaurantId = 2, Name = "A2" });
        var meat = new StockItem { Id = 1, CompanyId = 1, Name = "Ət" };
        var salt = new StockItem { Id = 2, CompanyId = 1, Name = "Duz" };
        var dish = new MenuItem { Id = 1, CompanyId = 1, Name = "Kabab", Price = 100m, MenuCategory = new MenuCategory { Id = 1, CompanyId = 1, Name = "Əsas" } };
        dish.RecipeLines.Add(new MenuItemRecipeLine { CompanyId = 1, StockItem = meat, QuantityPerPortion = 1 });
        dish.RecipeLines.Add(new MenuItemRecipeLine { CompanyId = 1, StockItem = salt, QuantityPerPortion = 1 });
        _db.MenuItems.Add(dish);
        void Bought(int id, int warehouse, StockItem item, decimal price) => _db.StockPurchases.Add(new StockPurchase
        {
            Id = id, CompanyId = 1, WarehouseId = warehouse, DocumentNo = $"A-{id}",
            Lines = { new StockPurchaseLine { StockItem = item, Quantity = 1, UnitPriceAzn = price } },
        });
        Bought(1, 1, meat, 10m);
        Bought(2, 2, meat, 30m);
        Bought(3, 1, salt, 2m);
        _db.SaveChanges();

        Assert.Equal(22m, Assert.Single(await Repository.GetFoodCostAsync(1, default)).Lines.Sum(l => l.UnitCost));      // 20 + 2
        Assert.Equal(32m, Assert.Single(await Repository.GetFoodCostAsync(1, default, 2)).Lines.Sum(l => l.UnitCost));   // own 30 + salt 2
    }

    [Fact]
    public async Task Receipts_are_narrowed_to_the_branch()
    {
        var page = await Repository.SearchReceiptsAsync(1, new SalesReceiptFilter { From = From, To = To, RestaurantId = 2 }, default);

        Assert.Equal("S-2", Assert.Single(page.Items).OrderNumber);
    }
}
