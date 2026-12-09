using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>Two requests read the same unfinished record; only the first of them may finish it.</summary>
public class DoubleSubmitTests
{
    private readonly string _database = Guid.NewGuid().ToString();

    private AppDbContext Db() => new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(_database).Options);

    [Fact]
    public async Task An_order_is_paid_only_once()
    {
        await using (var db = Db())
        {
            db.Orders.Add(new Order { Id = 1, CompanyId = 1, OrderNumber = "O-1" });
            await db.SaveChangesAsync();
        }
        await using var first = Db();
        await using var second = Db();
        var one = await first.Orders.SingleAsync();
        var two = await second.Orders.SingleAsync();

        one.IsPaid = true;
        await first.SaveChangesAsync();
        two.IsPaid = true;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [Fact]
    public async Task A_stale_screen_cannot_turn_a_paid_order_back_into_an_unpaid_one()
    {
        await using (var db = Db())
        {
            db.Orders.Add(new Order { Id = 1, CompanyId = 1, OrderNumber = "O-1" });
            await db.SaveChangesAsync();
        }
        await using var cashier = Db();
        await using var waiter = Db();
        var paid = await cashier.Orders.SingleAsync();
        var stale = await waiter.Orders.SingleAsync();
        paid.IsPaid = true;
        await cashier.SaveChangesAsync();

        // Update() writes every column, the old "not paid" included.
        waiter.Orders.Update(stale);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => waiter.SaveChangesAsync());
    }

    [Fact]
    public async Task A_stock_entry_document_is_approved_only_once()
    {
        await using (var db = Db())
        {
            db.WarehouseStockDocuments.Add(new WarehouseStockDocument { Id = 1, CompanyId = 1, DocumentNo = "WSD-1", WarehouseId = 1 });
            await db.SaveChangesAsync();
        }
        await using var first = Db();
        await using var second = Db();
        var one = await first.WarehouseStockDocuments.SingleAsync();
        var two = await second.WarehouseStockDocuments.SingleAsync();

        one.Status = WarehouseStockDocumentStatus.Approved;
        await first.SaveChangesAsync();
        two.Status = WarehouseStockDocumentStatus.Approved;

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }
}
