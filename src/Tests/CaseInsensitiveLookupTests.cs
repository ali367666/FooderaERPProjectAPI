using Application.AuditLogs.Dtos.Request;
using Domain.Entities;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>
/// Names, codes and searches ignore letter case on SQL Server but not on PostgreSQL (nor on EF InMemory), so the repositories must lower-case both
/// sides themselves. These run on the case-sensitive InMemory provider, so they fail if a lookup relies on the database collation.
/// </summary>
public class CaseInsensitiveLookupTests
{
    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    // ---- duplicate names ----

    [Fact]
    public async Task A_department_name_is_taken_whatever_its_letter_case()
    {
        _db.Departments.Add(new Department { CompanyId = 1, Name = "Mətbəx" });
        _db.SaveChanges();
        var repo = new DepartmentRepository(_db);

        Assert.True(await repo.ExistsByNameAsync(1, "MƏTBƏX", default));
        Assert.True(await repo.ExistsByNameAsync(1, "mətbəx", default));
        Assert.False(await repo.ExistsByNameAsync(2, "mətbəx", default));       // another company
        Assert.False(await repo.ExistsByNameAsync(1, "Bar", default));
    }

    [Fact]
    public async Task A_printer_name_is_taken_whatever_its_letter_case_but_not_by_the_printer_itself()
    {
        _db.Printers.Add(new Printer { Id = 1, RestaurantId = 5, CompanyId = 1, Name = "Kitchen", IpAddress = "1.1.1.1" });
        _db.SaveChanges();
        var repo = new PrinterRepository(_db);

        Assert.True(await repo.ExistsByNameAsync(5, "KITCHEN", null, default));
        Assert.False(await repo.ExistsByNameAsync(5, "KITCHEN", 1, default));   // renaming itself to another case is fine
        Assert.False(await repo.ExistsByNameAsync(6, "kitchen", null, default));
    }

    [Fact]
    public async Task A_table_name_is_taken_whatever_its_letter_case()
    {
        _db.RestaurantTables.Add(new RestaurantTable { Id = 1, CompanyId = 1, RestaurantId = 5, SectionId = null, Name = "Masa 1" });
        _db.SaveChanges();
        var repo = new RestaurantTableRepository(_db);

        Assert.True(await repo.ExistsByNameAsync(1, 5, null, "MASA 1", default));
        Assert.False(await repo.ExistsByNameAsync(1, 5, null, 1, "MASA 1", default));
    }

    // ---- codes ----

    [Fact]
    public async Task A_discount_code_is_found_and_taken_whatever_its_letter_case()
    {
        _db.Discounts.Add(new Discount { Id = 1, CompanyId = 1, Code = "Summer10", Name = "Summer" });
        _db.SaveChanges();
        var repo = new DiscountRepository(_db);

        Assert.NotNull(await repo.GetByCodeAsync("SUMMER10", 1, default));
        Assert.True(await repo.CodeExistsAsync("summer10", 1, null, default));
        Assert.False(await repo.CodeExistsAsync("summer10", 1, 1, default));
        Assert.Null(await repo.GetByCodeAsync("summer10", 2, default));
    }

    [Fact]
    public async Task A_store_customer_code_is_taken_and_found_at_the_till_whatever_its_letter_case()
    {
        _db.StoreCustomers.Add(new StoreCustomer { Id = 1, CompanyId = 1, Code = "VIP-1", Name = "Əli", Phone = "055" });
        _db.SaveChanges();
        var repo = new StoreCustomerRepository(_db);

        Assert.True(await repo.CodeExistsAsync(1, "vip-1", null, default));
        Assert.False(await repo.CodeExistsAsync(1, "vip-1", 1, default));
        Assert.Equal(1, (await repo.FindCustomerAsync(1, " vip-1 ", default))?.Id);
    }

    [Fact]
    public async Task A_store_product_sku_is_taken_and_found_whatever_its_letter_case()
    {
        _db.StoreProducts.Add(new StoreProduct { Id = 1, CompanyId = 1, Name = "Süd", Sku = "SUD-1", SalePrice = 1m, Unit = UnitOfMeasure.Piece });
        _db.SaveChanges();
        var repo = new StoreRepository(_db);

        Assert.True(await repo.SkuTakenAsync(1, "sud-1", null, default));
        Assert.False(await repo.SkuTakenAsync(1, "sud-1", 1, default));
        Assert.Equal(1, (await repo.FindProductByCodeAsync(1, "Sud-1", default))?.Id);
    }

    // ---- searches ----

    [Fact]
    public async Task The_audit_log_search_ignores_letter_case_in_every_filter()
    {
        _db.AuditLogs.Add(new AuditLog { EntityName = "Warehouse", EntityId = "AbC1", ActionType = "Update", Message = "Anbar Dəyişdi", NewValues = "{\"Name\":\"Soyuducu\"}", CompanyId = 1 });
        _db.AuditLogs.Add(new AuditLog { EntityName = "Order", EntityId = "9", ActionType = "Create", Message = "x", CompanyId = 1 });
        _db.SaveChanges();
        var repo = new AuditLogRepository(_db);

        async Task<int> Count(Action<AuditLogPageFilter> f)
        {
            var filter = new AuditLogPageFilter { CompanyId = 1 };
            f(filter);
            return (await repo.GetPageAsync(filter, default)).TotalCount;
        }

        Assert.Equal(1, await Count(f => f.Search = "ANBAR"));
        Assert.Equal(1, await Count(f => f.Search = "soyuducu"));
        Assert.Equal(1, await Count(f => f.EntityName = "WAREHOUSE"));
        Assert.Equal(1, await Count(f => f.EntityId = "abc"));
        Assert.Equal(1, await Count(f => f.ActionType = "UPDATE"));
        Assert.Equal(0, await Count(f => f.Search = "yoxdur"));
    }
}
