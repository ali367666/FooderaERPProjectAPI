using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CompanyDataReset.Dtos.Response;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

/// <summary>
/// Empties a company. What is deleted is listed table by table: a new table is not touched until it is added here. The company, its
/// branches, warehouses, users, roles, employees, devices, settings, licence and the audit log are never listed.
/// </summary>
public class CompanyDataResetRepository : ICompanyDataResetRepository
{
    private readonly AppDbContext _db;
    private readonly Application.Common.Interfaces.Abstracts.Services.IQueryCache? _cache;

    public CompanyDataResetRepository(AppDbContext db, Application.Common.Interfaces.Abstracts.Services.IQueryCache? cache = null)
    {
        _db = db;
        _cache = cache;
    }

    private sealed record DataStep(string Name, Func<CancellationToken, Task<int>> Count, Func<CancellationToken, Task<int>> Delete);

    private static DataStep Step<T>(string name, IQueryable<T> rows) where T : class =>
        new(name, ct => rows.CountAsync(ct), ct => rows.ExecuteDeleteAsync(ct));

    // The order matters: rows that point at others are deleted first.
    private DataStep[] Operations(int id) => new[]
    {
        Step("Satış qaytarmaları", _db.StoreSaleReturnLines.Where(x => _db.StoreSaleReturns.Any(p => p.Id == x.StoreSaleReturnId && p.CompanyId == id))),
        Step("Satış qaytarmaları", _db.StoreSaleReturns.Where(x => x.CompanyId == id)),
        Step("Seriya nömrələri", _db.StoreSerialEvents.Where(x => _db.StoreSerialUnits.Any(p => p.Id == x.StoreSerialUnitId && p.CompanyId == id))),
        Step("Seriya nömrələri", _db.StoreSerialUnits.Where(x => x.CompanyId == id)),
        Step("Satışlar", _db.StoreSalePayments.Where(x => _db.StoreSales.Any(p => p.Id == x.StoreSaleId && p.CompanyId == id))),
        Step("Satışlar", _db.StoreSaleLines.Where(x => _db.StoreSales.Any(p => p.Id == x.StoreSaleId && p.CompanyId == id))),
        Step("Saxlanılan çeklər", _db.StoreHeldSales.Where(x => x.CompanyId == id)),
        Step("Satışlar", _db.StoreSales.Where(x => x.CompanyId == id)),
        Step("Alış qaytarmaları", _db.StorePurchaseReturnLines.Where(x => _db.StorePurchaseReturns.Any(p => p.Id == x.StorePurchaseReturnId && p.CompanyId == id))),
        Step("Alış qaytarmaları", _db.StorePurchaseReturns.Where(x => x.CompanyId == id)),
        Step("Təchizatçı ödənişləri", _db.StorePaymentAllocations.Where(x => _db.StoreSupplierPayments.Any(p => p.Id == x.StoreSupplierPaymentId && p.CompanyId == id))),
        Step("Təchizatçı ödənişləri", _db.StoreSupplierPayments.Where(x => x.CompanyId == id)),
        Step("Alışlar", _db.StorePurchaseLines.Where(x => _db.StorePurchases.Any(p => p.Id == x.StorePurchaseId && p.CompanyId == id))),
        Step("Alışlar", _db.StorePurchases.Where(x => x.CompanyId == id)),
        Step("Müştəri ödənişləri", _db.StoreCustomerPayments.Where(x => x.CompanyId == id)),
        Step("Kassa hərəkətləri", _db.StoreCashMovements.Where(x => x.CompanyId == id)),
        Step("Xərclər", _db.StoreExpenseLines.Where(x => _db.StoreExpenses.Any(p => p.Id == x.StoreExpenseId && p.CompanyId == id))),
        Step("Xərclər", _db.StoreExpenses.Where(x => x.CompanyId == id)),
        Step("Növbələr", _db.StoreCashShifts.Where(x => x.CompanyId == id)),
        Step("İnventarizasiyalar", _db.StoreInventoryLines.Where(x => _db.StoreInventories.Any(p => p.Id == x.StoreInventoryId && p.CompanyId == id))),
        Step("İnventarizasiyalar", _db.StoreInventories.Where(x => x.CompanyId == id)),
        Step("Transferlər", _db.StoreTransferLines.Where(x => _db.StoreTransfers.Any(p => p.Id == x.StoreTransferId && p.CompanyId == id))),
        Step("Transferlər", _db.StoreTransfers.Where(x => x.CompanyId == id)),
        Step("Stok qalıqları və hərəkətləri", _db.StoreStockBalances.Where(x => x.CompanyId == id)),
        Step("Stok qalıqları və hərəkətləri", _db.StoreStockMovements.Where(x => x.CompanyId == id)),
        Step("Stok qalıqları və hərəkətləri", _db.StoreCostLayers.Where(x => x.CompanyId == id)),
        Step("Bonus və hesablaşmalar", _db.StoreBonusEntries.Where(x => x.CompanyId == id)),
        Step("Bonus və hesablaşmalar", _db.StoreLedgerEntries.Where(x => x.CompanyId == id)),
        Step("Təsdiq və sinxron qeydləri", _db.StoreApprovalLogs.Where(x => x.CompanyId == id)),
        Step("Təsdiq və sinxron qeydləri", _db.StoreSyncOperations.Where(x => x.CompanyId == id)),
        Step("Silinmə işarələri", _db.StoreDeletionMarks.Where(x => x.CompanyId == id && (int)x.ObjectType >= 100)),
        Step("Restoran qaytarmaları", _db.SaleReturnLines.Where(x => _db.SaleReturns.Any(p => p.Id == x.SaleReturnId && p.CompanyId == id))),
        Step("Restoran qaytarmaları", _db.SaleReturns.Where(x => x.CompanyId == id)),
        Step("Kontragent borc qeydləri", _db.CounterpartyDebtEntries.Where(x => x.CompanyId == id)),
        Step("Sifariş ödənişləri", _db.OrderPaymentLines.Where(x => _db.OrderPayments.Any(p => p.Id == x.OrderPaymentId && p.CompanyId == id))),
        Step("Sifariş ödənişləri", _db.OrderPayments.Where(x => _db.Orders.Any(p => p.Id == x.OrderId && p.CompanyId == id))),
        Step("Sifarişlər", _db.OrderTables.Where(x => _db.Orders.Any(p => p.Id == x.OrderId && p.CompanyId == id))),
        Step("Sifarişlər", _db.OrderLines.Where(x => _db.Orders.Any(p => p.Id == x.OrderId && p.CompanyId == id))),
        Step("Sifariş ləğvləri", _db.OrderCancellations.Where(x => x.CompanyId == id)),
        Step("Sifarişlər", _db.Orders.Where(x => x.CompanyId == id)),
        Step("Rezervasiyalar", _db.ReservationTables.Where(x => _db.Reservations.Any(p => p.Id == x.ReservationId && p.CompanyId == id))),
        Step("Rezervasiyalar", _db.Reservations.Where(x => x.CompanyId == id)),
        Step("Növbələr", _db.Shifts.Where(x => x.CompanyId == id)),
        Step("Kassa hərəkətləri", _db.CashMovements.Where(x => x.CompanyId == id)),
        Step("Maliyyə qeydləri", _db.FinanceEntries.Where(x => x.CompanyId == id)),
        Step("Şirkət depoziti", _db.CompanyDeposits.Where(x => x.CompanyId == id)),
        Step("Anbar hərəkətləri", _db.StockMovements.Where(x => x.CompanyId == id)),
        Step("Anbar alış qaytarmaları", _db.StockPurchaseReturnLines.Where(x => _db.StockPurchaseReturns.Any(p => p.Id == x.StockPurchaseReturnId && p.CompanyId == id))),
        Step("Anbar alış qaytarmaları", _db.StockPurchaseReturns.Where(x => _db.StockPurchases.Any(p => p.Id == x.StockPurchaseId && p.CompanyId == id))),
        Step("Silinmə aktları", _db.StockWriteOffs.Where(x => x.CompanyId == id)),
        Step("Anbar alışları", _db.StockPurchasePayments.Where(x => _db.StockPurchases.Any(p => p.Id == x.StockPurchaseId && p.CompanyId == id))),
        Step("Anbar alışları", _db.StockPurchaseLines.Where(x => _db.StockPurchases.Any(p => p.Id == x.StockPurchaseId && p.CompanyId == id))),
        Step("Anbar alışları", _db.StockPurchases.Where(x => x.CompanyId == id)),
        Step("Anbar sorğuları", _db.StockRequestLines.Where(x => _db.StockRequests.Any(p => p.Id == x.StockRequestId && p.CompanyId == id))),
        Step("Anbar sorğuları", _db.StockRequests.Where(x => x.CompanyId == id)),
        Step("Anbar sənədləri", _db.WarehouseStockLines.Where(x => _db.WarehouseStockDocuments.Any(p => p.Id == x.WarehouseStockDocumentId && p.CompanyId == id))),
        Step("Anbar sənədləri", _db.WarehouseStockDocuments.Where(x => x.CompanyId == id)),
        Step("Anbar qalıqları", _db.WarehouseStocks.Where(x => x.CompanyId == id)),
        Step("Bildirişlər", _db.Notifications.Where(x => x.CompanyId == id)),
        Step("QR menyu baxışları", _db.QrMenuScans.Where(x => _db.Restaurants.Any(r => r.Id == x.RestaurantId && r.CompanyId == id))),
    };

    private DataStep[] Catalogs(int id) => new[]
    {
        Step("Sürətli düymələr", _db.StoreQuickSlots.Where(x => x.CompanyId == id)),
        Step("Qiymət tarixçəsi", _db.StorePriceHistories.Where(x => x.CompanyId == id)),
        Step("Mağaza məhsulları", _db.StoreBranchPrices.Where(x => x.CompanyId == id)),
        Step("Mağaza məhsulları", _db.StoreProductBarcodes.Where(x => _db.StoreProducts.Any(p => p.Id == x.StoreProductId && p.CompanyId == id))),
        Step("Mağaza məhsulları", _db.StoreProducts.Where(x => x.CompanyId == id)),
        Step("Mağaza kateqoriyaları", _db.StoreCategories.Where(x => x.CompanyId == id)),
        Step("Müştərilər", _db.StoreCustomers.Where(x => x.CompanyId == id)),
        Step("Təchizatçılar", _db.StoreSuppliers.Where(x => x.CompanyId == id)),
        Step("Xərc maddələri", _db.StoreExpenseItems.Where(x => x.CompanyId == id)),
        Step("Silinmə işarələri", _db.StoreDeletionMarks.Where(x => x.CompanyId == id && (int)x.ObjectType < 100)),
        Step("QR menyu", _db.PublicMenuSnapshots.Where(x => x.CompanyId == id)),
        Step("Menyu", _db.MenuItemSetComponents.Where(x => _db.MenuItems.Any(p => p.Id == x.SetMenuItemId && p.CompanyId == id))),
        Step("Reseptlər", _db.MenuItemRecipeLines.Where(x => _db.MenuItems.Any(p => p.Id == x.MenuItemId && p.CompanyId == id))),
        Step("Menyu", _db.MenuItems.Where(x => x.CompanyId == id)),
        Step("Menyu kateqoriyaları", _db.MenuCategories.Where(x => x.CompanyId == id)),
        Step("Anbar malları", _db.StockItems.Where(x => x.CompanyId == id)),
        Step("Anbar kateqoriyaları", _db.Categories.Where(x => x.CompanyId == id)),
        Step("Kontragentlər", _db.Counterparties.Where(x => x.CompanyId == id)),
        Step("Kontragent kateqoriyaları", _db.CounterpartyCategories.Where(x => x.CompanyId == id)),
        Step("Endirimlər", _db.Discounts.Where(x => x.CompanyId == id)),
        Step("Kassa xərc kateqoriyaları", _db.CashExpenseCategories.Where(x => x.CompanyId == id)),
    };

    public Task<string?> GetCompanyNameAsync(int companyId, CancellationToken ct) =>
        _db.Companies.Where(x => x.Id == companyId && x.CompanyCode != Domain.Constants.PlatformCompany.Code).Select(x => (string?)x.Name).FirstOrDefaultAsync(ct);

    public Task<List<CompanyDataCountResponse>> CountOperationsAsync(int companyId, CancellationToken ct) =>
        RunAsync(Operations(companyId), delete: false, ct);

    public Task<List<CompanyDataCountResponse>> CountCatalogsAsync(int companyId, CancellationToken ct) =>
        RunAsync(Catalogs(companyId), delete: false, ct);

    public async Task<List<CompanyDataCountResponse>> ResetAsync(
        int companyId, bool operations, bool catalogs, int? userId, CancellationToken ct)
    {
        var result = await ResetCoreAsync(companyId, operations, catalogs, userId, ct);

        // The rows were deleted by statements the change tracker never saw: drop every cached answer of the company.
        if (_cache is not null)
            await _cache.InvalidateAsync(companyId, new[] { Application.Common.Caching.CacheTag.CompanyWide }, CancellationToken.None);
        return result;
    }

    /// <summary>Deletes every document and movement of the company. The caller holds the transaction.</summary>
    public async Task<List<CompanyDataCountResponse>> ClearOperationsAsync(int companyId, CancellationToken ct)
    {
        var deleted = await RunAsync(Operations(companyId), delete: true, ct);
        // Figures kept on the catalogs that came from the deleted documents.
        await _db.Counterparties.Where(x => x.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CurrentDebtAmount, 0m), ct);
        await _db.RestaurantTables.Where(x => x.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsOccupied, false), ct);
        await _db.StockItems.Where(x => x.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AverageCostAzn, (decimal?)null), ct);
        await _db.StoreProducts.Where(x => x.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.AverageCost, 0m), ct);
        await _db.Discounts.Where(x => x.CompanyId == companyId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedCount, 0), ct);
        return deleted;
    }

    private async Task<List<CompanyDataCountResponse>> ResetCoreAsync(
        int companyId, bool operations, bool catalogs, int? userId, CancellationToken ct)
    {
        _db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
        return await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            var deleted = new List<CompanyDataCountResponse>();

            if (operations)
                deleted.AddRange(await ClearOperationsAsync(companyId, ct));

            if (catalogs)
                deleted.AddRange(await RunAsync(Catalogs(companyId), delete: true, ct));

            var result = deleted.Where(x => x.Count > 0).ToList();
            var what = operations && catalogs ? "əməliyyatlar və soraqçalar" : operations ? "əməliyyatlar" : "soraqçalar";
            _db.AuditLogs.Add(new AuditLog
            {
                EntityName = "CompanyData",
                EntityId = companyId.ToString(),
                ActionType = "Delete",
                Message = $"Şirkətin datası sıfırlandı: {what}.",
                NewValues = string.Join("; ", result.Select(x => $"{x.Name}: {x.Count}")),
                UserId = userId,
                CompanyId = companyId,
                IsSuccess = true,
            });
            // So that the company's restaurant servers clear their own records too.
            _db.DataResetMarks.Add(new Domain.Entities.Sync.DataResetMark
            {
                CompanyId = companyId, Catalogs = catalogs, CreatedAtUtc = DateTime.UtcNow,
            });
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        });
    }

    /// <summary>Counts or deletes step by step; steps with the same name are added together.</summary>
    private static async Task<List<CompanyDataCountResponse>> RunAsync(DataStep[] steps, bool delete, CancellationToken ct)
    {
        var rows = new List<(string Name, int Count)>();
        foreach (var step in steps)
            rows.Add((step.Name, delete ? await step.Delete(ct) : await step.Count(ct)));

        return rows.GroupBy(x => x.Name)
            .Select(g => new CompanyDataCountResponse { Name = g.Key, Count = g.Sum(x => x.Count) })
            .ToList();
    }
}
