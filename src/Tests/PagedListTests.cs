using Application.Common.Interfaces;
using Application.Common.Responce;
using Application.Order.Models;
using Application.Order.Queries.GetOrdersPage;
using Application.StockMovements.Queries.SearchStockMovementsPage;
using Application.WarehouseStock.Queries.SearchDocumentsPage;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>
/// The lists that used to load everything now come a page at a time. These run the real repositories and handlers on InMemory:
/// the page, the total, the order, the filters and the company scope.
/// </summary>
public class PagedListTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public PagedListTests()
    {
        foreach (var company in new[] { 1, 2 })
        {
            _db.Warehouses.Add(new Warehouse { Id = company * 10, CompanyId = company, Name = $"Anbar {company}" });
            _db.Warehouses.Add(new Warehouse { Id = company * 10 + 1, CompanyId = company, Name = $"Soyuducu {company}" });
            _db.StockItems.Add(new StockItem { Id = company, CompanyId = company, Name = company == 1 ? "Süd" : "Pendir", CategoryId = 1 });
        }
        _db.Restaurants.Add(new Restaurant { Id = 1, CompanyId = 1, Name = "Mərkəz" });
        _db.Restaurants.Add(new Restaurant { Id = 2, CompanyId = 1, Name = "Sahil" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 1, Name = "Masa 1" });
        _db.RestaurantTables.Add(new RestaurantTable { Id = 2, CompanyId = 1, RestaurantId = 2, Name = "Masa 2" });
        _db.Employees.Add(new Employee { Id = 1, CompanyId = 1, FirstName = "Aygün", LastName = "Əliyeva", RestaurantId = 1 });
        _db.SaveChanges();
    }

    private static ICurrentUserService Tenant(int companyId)
    {
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(companyId);
        user.IsSuperAdmin.Returns(false);
        return user;
    }

    private static ICurrentUserService SuperAdmin()
    {
        var user = Substitute.For<ICurrentUserService>();
        user.IsSuperAdmin.Returns(true);
        return user;
    }

    // ---- PageRequest ----

    [Theory]
    [InlineData(1, 25, 1, 25, 0)]
    [InlineData(3, 10, 3, 10, 20)]
    [InlineData(0, 25, 1, 25, 0)]        // page below 1 -> first page
    [InlineData(-5, 25, 1, 25, 0)]
    [InlineData(2, 0, 2, 25, 25)]        // no size -> the default
    [InlineData(1, -1, 1, 25, 0)]
    [InlineData(1, 100000, 1, 200, 0)]   // never more than the maximum at once
    [InlineData(2, 100000, 2, 200, 200)]
    public void A_requested_page_is_kept_inside_sane_bounds(int page, int size, int expectedPage, int expectedSize, int expectedSkip)
    {
        var (p, s, skip) = PageRequest.Normalize(page, size);

        Assert.Equal((expectedPage, expectedSize, expectedSkip), (p, s, skip));
    }

    // ---- stock movements ----

    private void SeedMovements(int count, int companyId = 1, int startId = 1)
    {
        for (var i = 0; i < count; i++)
            _db.StockMovements.Add(new StockMovement
            {
                Id = startId + i, CompanyId = companyId, WarehouseId = companyId * 10, StockItemId = companyId,
                Type = StockMovementType.PurchaseIn, SourceType = StockMovementSourceType.StockPurchase,
                MovementDate = T0.AddHours(i), Quantity = 1 + i, SourceDocumentNo = $"D-{companyId}-{i}",
            });
        _db.SaveChanges();
    }

    [Fact]
    public async Task A_movements_page_is_newest_first_with_the_total_of_all_pages()
    {
        SeedMovements(30);
        var repo = new StockMovementRepository(_db);

        var (first, total) = await repo.SearchPageAsync(1, null, null, null, 0, 10, default);
        var (third, _) = await repo.SearchPageAsync(1, null, null, null, 20, 10, default);

        Assert.Equal(30, total);
        Assert.Equal(10, first.Count);
        Assert.Equal(30, first[0].Id);                  // the newest movement
        Assert.Equal(10, third[0].Id);                  // page 3 starts at the 21st newest
        Assert.Equal(1, third[^1].Id);
        Assert.All(first, m => Assert.NotNull(m.StockItem));   // the names the list shows are loaded
    }

    [Fact]
    public async Task A_page_past_the_end_is_empty_but_still_knows_the_total()
    {
        SeedMovements(5);

        var (items, total) = await new StockMovementRepository(_db).SearchPageAsync(1, null, null, null, 50, 10, default);

        Assert.Empty(items);
        Assert.Equal(5, total);
    }

    [Fact]
    public async Task The_movements_search_narrows_the_total_and_ignores_letter_case()
    {
        SeedMovements(3);
        SeedMovements(2, companyId: 2, startId: 100);
        var repo = new StockMovementRepository(_db);

        var (_, byItem) = await repo.SearchPageAsync(null, "SÜD", null, null, 0, 10, default);
        var (_, byDocument) = await repo.SearchPageAsync(1, "d-1-2", null, null, 0, 10, default);

        Assert.Equal(3, byItem);          // only the "Süd" movements, whatever the case
        Assert.Equal(1, byDocument);
    }

    [Fact]
    public async Task The_movements_date_range_keeps_the_movements_inside_it_both_ends_included()
    {
        SeedMovements(10);   // T0 + 0..9 hours
        var repo = new StockMovementRepository(_db);

        var (items, total) = await repo.SearchPageAsync(1, null, T0.AddHours(2), T0.AddHours(4), 0, 50, default);

        Assert.Equal(3, total);
        Assert.Equal(new[] { 5, 4, 3 }, items.Select(m => m.Id).ToArray());
    }

    [Fact]
    public async Task No_company_means_every_company_but_a_company_means_only_its_own()
    {
        SeedMovements(3);
        SeedMovements(4, companyId: 2, startId: 100);
        var repo = new StockMovementRepository(_db);

        Assert.Equal(7, (await repo.SearchPageAsync(null, null, null, null, 0, 50, default)).Total);
        Assert.Equal(3, (await repo.SearchPageAsync(1, null, null, null, 0, 50, default)).Total);
        Assert.Equal(4, (await repo.SearchPageAsync(2, null, null, null, 0, 50, default)).Total);
    }

    [Fact]
    public async Task The_plain_movements_search_can_start_from_a_moment_for_the_dashboard()
    {
        SeedMovements(10);
        var repo = new StockMovementRepository(_db);

        var all = await repo.SearchByCompanyAsync(1, null, null, default);
        var recent = await repo.SearchByCompanyAsync(1, null, T0.AddHours(7), default);

        Assert.Equal(10, all.Count);
        Assert.Equal(new[] { 10, 9, 8 }, recent.Select(m => m.Id).ToArray());
    }

    [Fact]
    public async Task A_tenant_cannot_page_into_another_companys_movements_through_the_request()
    {
        SeedMovements(3);
        SeedMovements(4, companyId: 2, startId: 100);
        var handler = new SearchStockMovementsPageQueryHandler(new StockMovementRepository(_db), Tenant(1));

        var result = await handler.Handle(new SearchStockMovementsPageQuery(2, null, null, null, 1, 25), default);

        Assert.Equal(3, result.Data!.TotalCount);                       // its own company, whatever the request says
        Assert.All(result.Data.Items, i => Assert.Equal(1, i.CompanyId));
    }

    [Fact]
    public async Task The_super_admin_picks_a_company_or_with_none_sees_all_of_them()
    {
        SeedMovements(3);
        SeedMovements(4, companyId: 2, startId: 100);
        var handler = new SearchStockMovementsPageQueryHandler(new StockMovementRepository(_db), SuperAdmin());

        Assert.Equal(7, (await handler.Handle(new SearchStockMovementsPageQuery(0, null, null, null, 1, 25), default)).Data!.TotalCount);
        Assert.Equal(4, (await handler.Handle(new SearchStockMovementsPageQuery(2, null, null, null, 1, 25), default)).Data!.TotalCount);
    }

    [Fact]
    public async Task The_movements_handler_reports_the_normalised_page_and_size()
    {
        SeedMovements(3);
        var handler = new SearchStockMovementsPageQueryHandler(new StockMovementRepository(_db), Tenant(1));

        var data = (await handler.Handle(new SearchStockMovementsPageQuery(1, null, null, null, 0, 100000), default)).Data!;

        Assert.Equal((1, 200), (data.Page, data.PageSize));
        Assert.Equal("Purchase (in)", data.Items[0].MovementType);      // the same labels as the plain list
    }

    // ---- warehouse documents ----

    private void SeedDocuments(int count, int companyId = 1, int startId = 1, int warehouseId = 10, int lines = 2)
    {
        for (var i = 0; i < count; i++)
        {
            var doc = new WarehouseStockDocument
            {
                Id = startId + i, CompanyId = companyId, WarehouseId = warehouseId, DocumentNo = $"WSD-{companyId}-{startId + i}",
                CreatedAtUtc = T0.AddHours(i),
            };
            for (var l = 0; l < lines; l++)
                doc.Lines.Add(new WarehouseStockLine { CompanyId = companyId, StockItemId = companyId, Quantity = 1, UnitId = 1 });
            _db.WarehouseStockDocuments.Add(doc);
        }
        _db.SaveChanges();
    }

    [Fact]
    public async Task A_documents_page_has_the_line_counts_without_loading_the_lines()
    {
        SeedDocuments(5, lines: 3);
        var repo = new WarehouseStockDocumentRepository(_db);

        var (items, lineCounts, total) = await repo.SearchPageAsync(1, null, null, null, null, 0, 3, default);

        Assert.Equal(5, total);
        Assert.Equal(new[] { 5, 4, 3 }, items.Select(d => d.Id).ToArray());   // newest first
        Assert.All(items, d => Assert.Equal(3, lineCounts[d.Id]));
        Assert.All(items, d => Assert.Empty(d.Lines));                          // the lines themselves were not loaded
        Assert.All(items, d => Assert.NotNull(d.Warehouse));
    }

    [Fact]
    public async Task Documents_are_filtered_by_warehouse_dates_and_search_before_they_are_counted()
    {
        SeedDocuments(4, warehouseId: 10);
        SeedDocuments(3, startId: 50, warehouseId: 11);
        var repo = new WarehouseStockDocumentRepository(_db);

        Assert.Equal(3, (await repo.SearchPageAsync(1, null, 11, null, null, 0, 50, default)).Total);
        Assert.Equal(2, (await repo.SearchPageAsync(1, null, 10, T0.AddHours(1), T0.AddHours(2), 0, 50, default)).Total);
        Assert.Equal(1, (await repo.SearchPageAsync(1, "wsd-1-52", null, null, null, 0, 50, default)).Total);
        Assert.Equal(1, (await repo.SearchPageAsync(1, "52", null, null, null, 0, 50, default)).Total);   // the id is found too
        Assert.Equal(3, (await repo.SearchPageAsync(1, "SOYUDUCU", null, null, null, 0, 50, default)).Total);   // by warehouse name, any case
    }

    [Fact]
    public async Task Documents_of_another_company_are_never_in_a_tenants_page()
    {
        SeedDocuments(3);
        SeedDocuments(2, companyId: 2, startId: 100, warehouseId: 20);
        var handler = new SearchWarehouseStockDocumentsPageQueryHandler(new WarehouseStockDocumentRepository(_db), Tenant(1));

        var result = await handler.Handle(new SearchWarehouseStockDocumentsPageQuery(2, null, null, null, null, 1, 25), default);

        Assert.Equal(3, result.Data!.TotalCount);
        Assert.All(result.Data.Items, i => Assert.Equal(1, i.CompanyId));
        Assert.All(result.Data.Items, i => Assert.Equal(2, i.LineCount));
    }

    [Fact]
    public async Task The_super_admin_sees_all_documents_with_no_company()
    {
        SeedDocuments(3);
        SeedDocuments(2, companyId: 2, startId: 100, warehouseId: 20);
        var handler = new SearchWarehouseStockDocumentsPageQueryHandler(new WarehouseStockDocumentRepository(_db), SuperAdmin());

        Assert.Equal(5, (await handler.Handle(new SearchWarehouseStockDocumentsPageQuery(0, null, null, null, null, 1, 25), default)).Data!.TotalCount);
    }

    // ---- orders ----

    private void SeedOrders(int count, int restaurantId = 1, OrderStatus status = OrderStatus.Open, int startId = 1, int lines = 2, int companyId = 1)
    {
        for (var i = 0; i < count; i++)
        {
            var order = new Order
            {
                Id = startId + i, CompanyId = companyId, OrderNumber = $"O-{startId + i}", RestaurantId = restaurantId,
                TableId = restaurantId, WaiterId = 1, Status = status, OpenedAt = T0.AddHours(i), CreatedAtUtc = T0.AddHours(i),
                IsPaid = status == OrderStatus.Paid, PaidAt = status == OrderStatus.Paid ? T0.AddHours(i) : null,
            };
            _db.Orders.Add(order);
        }
        _db.SaveChanges();
    }

    [Fact]
    public async Task An_orders_page_is_newest_first_and_each_order_appears_once()
    {
        SeedOrders(12);
        var repo = new OrderRepository(_db);

        var (page1, total) = await repo.GetPageAsync(1, null, null, null, 0, 5, default);
        var (page3, _) = await repo.GetPageAsync(1, null, null, null, 10, 5, default);

        Assert.Equal(12, total);
        Assert.Equal(new[] { 12, 11, 10, 9, 8 }, page1.Select(o => o.Id).ToArray());
        Assert.Equal(new[] { 2, 1 }, page3.Select(o => o.Id).ToArray());
        Assert.All(page1, o => Assert.Equal("Mərkəz", o.Restaurant.Name));   // the details the rows show are loaded
    }

    [Fact]
    public async Task The_orders_opened_range_status_and_branch_narrow_the_page_and_its_total()
    {
        SeedOrders(5, restaurantId: 1, status: OrderStatus.Open);
        SeedOrders(3, restaurantId: 2, status: OrderStatus.Paid, startId: 20);
        var repo = new OrderRepository(_db);

        // Opened between hours 1 and 3: open orders at 1, 2, 3 and paid orders at 1, 2.
        Assert.Equal(5, (await repo.GetPageAsync(1, null, T0.AddHours(1), T0.AddHours(3), 0, 50, default)).Total);
        Assert.Equal(3, (await repo.GetPageAsync(1, new OrderListFilter(Statuses: new[] { OrderStatus.Paid }), null, null, 0, 50, default)).Total);
        Assert.Equal(5, (await repo.GetPageAsync(1, new OrderListFilter(RestaurantId: 1), null, null, 0, 50, default)).Total);
    }

    [Fact]
    public async Task Another_companys_orders_are_never_in_a_page()
    {
        SeedOrders(3);
        SeedOrders(2, startId: 100, companyId: 2);

        var (items, total) = await new OrderRepository(_db).GetPageAsync(1, null, null, null, 0, 50, default);

        Assert.Equal(3, total);
        Assert.All(items, o => Assert.Equal(1, o.CompanyId));
    }

    [Fact]
    public async Task The_orders_page_handler_uses_the_users_company_and_bounds_the_page()
    {
        SeedOrders(3);
        SeedOrders(2, startId: 100, companyId: 2);
        var handler = new GetOrdersPageQueryHandler(new OrderRepository(_db), Tenant(1));

        var page = await handler.Handle(new GetOrdersPageQuery(null, null, null, 0, 100000), default);

        Assert.Equal(3, page.TotalCount);
        Assert.Equal((1, 200), (page.Page, page.PageSize));
        Assert.Equal(3, page.Items.Count);
    }

    // ---- the plain orders list with the new filters ----

    [Fact]
    public async Task The_plain_orders_list_can_keep_only_the_live_orders_of_one_branch()
    {
        SeedOrders(2, restaurantId: 1, status: OrderStatus.Open);
        SeedOrders(2, restaurantId: 1, status: OrderStatus.Paid, startId: 10);
        SeedOrders(1, restaurantId: 1, status: OrderStatus.Cancelled, startId: 20);
        SeedOrders(2, restaurantId: 2, status: OrderStatus.Open, startId: 30);
        var repo = new OrderRepository(_db);

        var live = await repo.GetAllAsync(1, new OrderListFilter(RestaurantId: 1, ExcludeFinished: true), default);

        Assert.Equal(new[] { 1, 2 }, live.Select(o => o.Id).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task The_plain_orders_list_can_keep_only_a_range_of_opened_or_paid_moments()
    {
        SeedOrders(6, status: OrderStatus.Paid);   // opened and paid at T0 + 0..5 hours
        var repo = new OrderRepository(_db);

        var opened = await repo.GetAllAsync(1, new OrderListFilter(OpenedFromUtc: T0.AddHours(4)), default);
        var paid = await repo.GetAllAsync(1, new OrderListFilter(PaidFromUtc: T0.AddHours(1), PaidToUtc: T0.AddHours(3)), default);

        Assert.Equal(new[] { 5, 6 }, opened.Select(o => o.Id).OrderBy(x => x).ToArray());
        Assert.Equal(new[] { 2, 3 }, paid.Select(o => o.Id).OrderBy(x => x).ToArray());   // the paid end is exclusive
    }
}
