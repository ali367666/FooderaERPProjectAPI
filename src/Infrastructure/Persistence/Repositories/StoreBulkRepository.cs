using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Bulk.Dtos.Request;
using Application.StoreMode.Bulk.Models;
using Domain.Constants;
using Domain.Entities.StoreMode;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

/// <summary>
/// Finding and deleting objects for the bulk processing page. An object is deleted only when nothing else points
/// at it: a posted document stays, and so does a catalog record any document uses.
/// </summary>
public class StoreBulkRepository : IStoreBulkRepository
{
    private const int MaxRows = 500;

    private readonly AppDbContext _context;

    public StoreBulkRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<List<StoreBulkRecord>> SearchAsync(
        int companyId, StoreBulkObjectType type, DateTime? fromUtc, DateTime? toUtc, string? search,
        int currentUserId, CancellationToken ct) =>
        LoadAsync(companyId, type, null, fromUtc, toUtc, search?.Trim().ToLower(), currentUserId, ct);

    public Task<List<StoreBulkRecord>> GetAsync(
        int companyId, StoreBulkObjectType type, IReadOnlyCollection<int> ids, int currentUserId, CancellationToken ct) =>
        LoadAsync(companyId, type, ids.ToList(), null, null, null, currentUserId, ct);

    private async Task<List<StoreBulkRecord>> LoadAsync(
        int companyId, StoreBulkObjectType type, List<int>? ids, DateTime? from, DateTime? to, string? q,
        int currentUserId, CancellationToken ct)
    {
        var rows = type switch
        {
            StoreBulkObjectType.Users => await UsersAsync(companyId, ids, q, currentUserId, ct),
            StoreBulkObjectType.Customers => await CustomersAsync(companyId, ids, q, ct),
            StoreBulkObjectType.Suppliers => await SuppliersAsync(companyId, ids, q, ct),
            StoreBulkObjectType.CashRegisters => await RegistersAsync(companyId, ids, q, ct),
            StoreBulkObjectType.ExpenseItems => await ExpenseItemsAsync(companyId, ids, q, ct),
            StoreBulkObjectType.Scales => await ScalesAsync(companyId, ids, q, ct),
            StoreBulkObjectType.Sales => await SalesAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.SaleReturns => await SaleReturnsAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.Purchases => await PurchasesAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.PurchaseReturns => await PurchaseReturnsAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.Transfers => await TransfersAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.Inventories => await InventoriesAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.Expenses => await ExpensesAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.CustomerPayments => await CustomerPaymentsAsync(companyId, ids, from, to, q, ct),
            StoreBulkObjectType.SupplierPayments => await SupplierPaymentsAsync(companyId, ids, from, to, q, ct),
            _ => new List<StoreBulkRecord>()
        };

        var found = rows.Select(r => r.Id).ToList();
        var marked = (await _context.StoreDeletionMarks
                .Where(m => m.CompanyId == companyId && m.ObjectType == type && found.Contains(m.ObjectId))
                .Select(m => m.ObjectId)
                .ToListAsync(ct))
            .ToHashSet();

        foreach (var row in rows)
        {
            row.Type = type;
            row.IsMarked = marked.Contains(row.Id);
        }

        return rows;
    }

    // ---- Catalogs ----------------------------------------------------------------------------

    private async Task<List<StoreBulkRecord>> UsersAsync(
        int companyId, List<int>? ids, string? q, int currentUserId, CancellationToken ct)
    {
        var protectedRoles = new[] { AppRoles.SuperAdmin.ToUpperInvariant(), AppRoles.CompanySuperAdmin.ToUpperInvariant() };
        var rows = await _context.Users.AsNoTracking()
            .Where(u => u.CompanyId == companyId
                && (ids == null || ids.Contains(u.Id))
                && (q == null || u.FullName.ToLower().Contains(q) || (u.UserName != null && u.UserName.ToLower().Contains(q))))
            .OrderBy(u => u.FullName).Take(MaxRows)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.UserName,
                u.IsActive,
                Protected = _context.UserRoles.Any(ur => ur.UserId == u.Id
                    && _context.Roles.Any(r => r.Id == ur.RoleId && protectedRoles.Contains(r.NormalizedName!))),
                Used = _context.StoreCashShifts.Any(x => x.CashierUserId == u.Id || x.ClosedByUserId == u.Id)
                    || _context.StoreSales.Any(x => x.CreatedByUserId == u.Id || x.CancelledByUserId == u.Id)
                    || _context.StoreSaleReturns.Any(x => x.CreatedByUserId == u.Id)
                    || _context.StorePurchases.Any(x => x.CreatedByUserId == u.Id || x.ConfirmedByUserId == u.Id)
                    || _context.StoreTransfers.Any(x => x.CreatedByUserId == u.Id || x.ShippedByUserId == u.Id || x.ReceivedByUserId == u.Id)
                    || _context.StoreInventories.Any(x => x.CreatedByUserId == u.Id || x.ConfirmedByUserId == u.Id)
                    || _context.StoreExpenses.Any(x => x.CreatedByUserId == u.Id)
                    || _context.StoreCustomerPayments.Any(x => x.CreatedByUserId == u.Id)
                    || _context.StoreSupplierPayments.Any(x => x.CreatedByUserId == u.Id)
                    || _context.StoreApprovalLogs.Any(x => x.ApprovedByUserId == u.Id)
                    || _context.Orders.Any(x => x.CreatedByUserId == u.Id || x.ProcessedByUserId == u.Id)
                    || _context.AuditLogs.Any(x => x.UserId == u.Id)
            })
            .ToListAsync(ct);

        return rows.Select(u => new StoreBulkRecord
        {
            Id = u.Id,
            Title = $"{u.FullName} ({u.UserName})",
            Status = u.IsActive ? "Aktiv" : "Passiv",
            BlockReason = u.Id == currentUserId ? "Özünüzü silə bilməzsiniz."
                : u.Protected ? "Baş administrator silinmir."
                : u.Used ? "Bu istifadəçinin sənəd və ya əməliyyat tarixçəsi var — silmək olmaz, passiv edin."
                : null
        }).ToList();
    }

    private async Task<List<StoreBulkRecord>> CustomersAsync(int companyId, List<int>? ids, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreCustomers.AsNoTracking()
            .Where(c => c.CompanyId == companyId && (ids == null || ids.Contains(c.Id))
                && (q == null || c.Name.ToLower().Contains(q) || c.Code.ToLower().Contains(q)))
            .OrderBy(c => c.Name).Take(MaxRows)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Code,
                c.IsActive,
                Used = _context.StoreSales.Any(x => x.StoreCustomerId == c.Id)
                    || _context.StoreCustomerPayments.Any(x => x.StoreCustomerId == c.Id)
                    || _context.StoreBonusEntries.Any(x => x.StoreCustomerId == c.Id)
                    || _context.StoreLedgerEntries.Any(x => x.PartyType == StoreLedgerPartyType.Customer && x.PartyId == c.Id)
            })
            .ToListAsync(ct);

        return rows.Select(c => Catalog(c.Id, $"{c.Name} ({c.Code})", c.IsActive,
            c.Used ? "Müştərinin satış, ödəniş və ya bonus tarixçəsi var." : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> SuppliersAsync(int companyId, List<int>? ids, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreSuppliers.AsNoTracking()
            .Where(s => s.CompanyId == companyId && (ids == null || ids.Contains(s.Id)) && (q == null || s.Name.ToLower().Contains(q)))
            .OrderBy(s => s.Name).Take(MaxRows)
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.IsActive,
                Used = _context.StorePurchases.Any(x => x.StoreSupplierId == s.Id)
                    || _context.StorePurchaseReturns.Any(x => x.StoreSupplierId == s.Id)
                    || _context.StoreSupplierPayments.Any(x => x.StoreSupplierId == s.Id)
                    || _context.StoreLedgerEntries.Any(x => x.PartyType == StoreLedgerPartyType.Supplier && x.PartyId == s.Id)
            })
            .ToListAsync(ct);

        return rows.Select(s => Catalog(s.Id, s.Name, s.IsActive,
            s.Used ? "Təchizatçının alış və ya ödəniş tarixçəsi var." : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> RegistersAsync(int companyId, List<int>? ids, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreCashRegisters.AsNoTracking()
            .Where(r => r.CompanyId == companyId && (ids == null || ids.Contains(r.Id)) && (q == null || r.Name.ToLower().Contains(q)))
            .OrderBy(r => r.Name).Take(MaxRows)
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.IsActive,
                Used = _context.StoreCashShifts.Any(x => x.StoreCashRegisterId == r.Id)
                    || _context.StoreSales.Any(x => x.StoreCashRegisterId == r.Id)
                    || _context.StoreExpenseLines.Any(x => x.StoreCashRegisterId == r.Id)
                    || _context.StoreHeldSales.Any(x => x.StoreCashRegisterId == r.Id)
            })
            .ToListAsync(ct);

        return rows.Select(r => Catalog(r.Id, r.Name, r.IsActive,
            r.Used ? "Kassada növbə, satış, xərc və ya saxlanılan çek var." : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> ExpenseItemsAsync(int companyId, List<int>? ids, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreExpenseItems.AsNoTracking()
            .Where(i => i.CompanyId == companyId && (ids == null || ids.Contains(i.Id)) && (q == null || i.Name.ToLower().Contains(q)))
            .OrderBy(i => i.Name).Take(MaxRows)
            .Select(i => new { i.Id, i.Name, i.IsActive, Used = _context.StoreExpenseLines.Any(x => x.StoreExpenseItemId == i.Id) })
            .ToListAsync(ct);

        return rows.Select(i => Catalog(i.Id, i.Name, i.IsActive, i.Used ? "Bu maddə ilə xərc yazılıb." : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> ScalesAsync(int companyId, List<int>? ids, string? q, CancellationToken ct)
    {
        var rows = await _context.ScaleDevices.AsNoTracking()
            .Where(s => s.CompanyId == companyId && (ids == null || ids.Contains(s.Id)) && (q == null || s.Name.ToLower().Contains(q)))
            .OrderBy(s => s.Name).Take(MaxRows)
            .Select(s => new { s.Id, s.Name, s.IsActive })
            .ToListAsync(ct);

        return rows.Select(s => Catalog(s.Id, s.Name, s.IsActive, null)).ToList();
    }

    private static StoreBulkRecord Catalog(int id, string title, bool active, string? block) =>
        new() { Id = id, Title = title, Status = active ? "Aktiv" : "Passiv", BlockReason = block };

    // ---- Documents ---------------------------------------------------------------------------

    private const string PostedStays = "Sənəd stok və ya hesablaşmaya təsir edib — tarixçədə qalır.";
    private const string CancelFirst = "Əvvəlcə sənədi ləğv edin.";

    private async Task<List<StoreBulkRecord>> SalesAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreSales.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.CreatedAtUtc >= from) && (to == null || x.CreatedAtUtc < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new
            {
                x.Id,
                x.DocumentNo,
                x.CreatedAtUtc,
                x.Status,
                x.Total,
                x.IsFiscal,
                x.FiscalStatus,
                HasReturn = _context.StoreSaleReturns.Any(r => r.StoreSaleId == x.Id || r.ExchangeSaleId == x.Id)
            })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.CreatedAtUtc,
            x.Status == StoreSaleStatus.Cancelled ? "Ləğv edilib" : "Tamamlanıb", x.Total,
            canCancel: x.Status == StoreSaleStatus.Completed && !x.HasReturn,
            block: x.HasReturn ? "Bu satışla bağlı qaytarma var."
                : x.Status != StoreSaleStatus.Cancelled ? CancelFirst
                : x.FiscalStatus == StoreFiscalStatus.Confirmed ? "Vergi kassasından keçmiş satış silinmir."
                : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> SaleReturnsAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreSaleReturns.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.CreatedAtUtc >= from) && (to == null || x.CreatedAtUtc < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new { x.Id, x.DocumentNo, x.CreatedAtUtc, x.TotalAmount })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.CreatedAtUtc, "Tamamlanıb", x.TotalAmount, false, PostedStays)).ToList();
    }

    private async Task<List<StoreBulkRecord>> PurchasesAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StorePurchases.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.PurchaseDate >= from) && (to == null || x.PurchaseDate < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new
            {
                x.Id,
                x.DocumentNo,
                x.PurchaseDate,
                x.Status,
                x.Total,
                x.ConfirmedAtUtc,
                Linked = _context.StorePurchaseReturns.Any(r => r.StorePurchaseId == x.Id)
                    || _context.StorePaymentAllocations.Any(a => a.StorePurchaseId == x.Id)
            })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.PurchaseDate,
            x.Status == StorePurchaseStatus.Draft ? "Qaralama" : x.Status == StorePurchaseStatus.Confirmed ? "Təsdiqlənib" : "Ləğv edilib",
            x.Total,
            canCancel: x.Status != StorePurchaseStatus.Cancelled,
            block: x.Linked ? "Alışla bağlı qaytarma və ya ödəniş var."
                : x.ConfirmedAtUtc != null ? (x.Status == StorePurchaseStatus.Confirmed ? CancelFirst + " Təsdiqlənmiş alış sonra da tarixçədə qalır." : PostedStays)
                : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> PurchaseReturnsAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StorePurchaseReturns.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.CreatedAtUtc >= from) && (to == null || x.CreatedAtUtc < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new { x.Id, x.DocumentNo, x.CreatedAtUtc, x.Total })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.CreatedAtUtc, "Tamamlanıb", x.Total, false, PostedStays)).ToList();
    }

    private async Task<List<StoreBulkRecord>> TransfersAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreTransfers.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.CreatedAtUtc >= from) && (to == null || x.CreatedAtUtc < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new { x.Id, x.DocumentNo, x.CreatedAtUtc, x.Status, x.ShippedAtUtc })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.CreatedAtUtc,
            x.Status switch
            {
                StoreTransferStatus.Draft => "Qaralama",
                StoreTransferStatus.Pending => "Gözləyir",
                StoreTransferStatus.Cancelled => "Ləğv edilib",
                StoreTransferStatus.Shipped => "Yoldadır",
                StoreTransferStatus.PartiallyReceived => "Qismən qəbul",
                _ => "Qəbul edilib"
            },
            null,
            canCancel: x.Status is StoreTransferStatus.Draft or StoreTransferStatus.Pending,
            block: x.ShippedAtUtc != null ? PostedStays : x.Status == StoreTransferStatus.Pending ? CancelFirst : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> InventoriesAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreInventories.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.CreatedAtUtc >= from) && (to == null || x.CreatedAtUtc < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new { x.Id, x.DocumentNo, x.CreatedAtUtc, x.Status })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.CreatedAtUtc,
            x.Status == StoreInventoryStatus.Draft ? "Qaralama" : x.Status == StoreInventoryStatus.Confirmed ? "Təsdiqlənib" : "Ləğv edilib",
            null,
            canCancel: x.Status == StoreInventoryStatus.Draft,
            block: x.Status == StoreInventoryStatus.Confirmed ? PostedStays : null)).ToList();
    }

    private async Task<List<StoreBulkRecord>> ExpensesAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreExpenses.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.DocumentDate >= from) && (to == null || x.DocumentDate < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new { x.Id, x.DocumentNo, x.DocumentDate, x.CancelledAtUtc, Total = x.Lines.Sum(l => l.Amount) })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.DocumentDate,
            x.CancelledAtUtc == null ? "Tamamlanıb" : "Ləğv edilib", x.Total, x.CancelledAtUtc == null,
            x.CancelledAtUtc == null ? CancelFirst + " Kassadan keçmiş xərc sonra da tarixçədə qalır." : PostedStays)).ToList();
    }

    private async Task<List<StoreBulkRecord>> CustomerPaymentsAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreCustomerPayments.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.CreatedAtUtc >= from) && (to == null || x.CreatedAtUtc < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new { x.Id, x.DocumentNo, x.CreatedAtUtc, x.Amount, x.ReversedAtUtc })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.CreatedAtUtc,
            x.ReversedAtUtc == null ? "Tamamlanıb" : "Ləğv edilib", x.Amount, x.ReversedAtUtc == null,
            x.ReversedAtUtc == null ? CancelFirst + " Ödəniş sonra da tarixçədə qalır." : PostedStays)).ToList();
    }

    private async Task<List<StoreBulkRecord>> SupplierPaymentsAsync(
        int companyId, List<int>? ids, DateTime? from, DateTime? to, string? q, CancellationToken ct)
    {
        var rows = await _context.StoreSupplierPayments.AsNoTracking()
            .Where(x => x.CompanyId == companyId && (ids == null || ids.Contains(x.Id))
                && (from == null || x.PaymentDate >= from) && (to == null || x.PaymentDate < to)
                && (q == null || x.DocumentNo.ToLower().Contains(q)))
            .OrderByDescending(x => x.Id).Take(MaxRows)
            .Select(x => new { x.Id, x.DocumentNo, x.PaymentDate, x.Amount, x.ReversedAtUtc })
            .ToListAsync(ct);

        return rows.Select(x => Document(x.Id, x.DocumentNo, x.PaymentDate,
            x.ReversedAtUtc == null ? "Tamamlanıb" : "Ləğv edilib", x.Amount, x.ReversedAtUtc == null,
            x.ReversedAtUtc == null ? CancelFirst + " Ödəniş sonra da tarixçədə qalır." : PostedStays)).ToList();
    }

    private static StoreBulkRecord Document(
        int id, string number, DateTime date, string status, decimal? amount, bool canCancel, string? block) =>
        new() { Id = id, Title = number, DateUtc = date, Status = status, Amount = amount, CanCancel = canCancel, BlockReason = block };

    // ---- Marks and deletion ------------------------------------------------------------------

    public async Task SetMarksAsync(
        int companyId, IReadOnlyCollection<StoreBulkKey> items, bool mark, int userId, CancellationToken ct)
    {
        foreach (var group in items.GroupBy(i => i.Type))
        {
            var ids = group.Select(i => i.Id).Distinct().ToList();
            var existing = await _context.StoreDeletionMarks
                .Where(m => m.CompanyId == companyId && m.ObjectType == group.Key && ids.Contains(m.ObjectId))
                .ToListAsync(ct);

            if (!mark)
            {
                _context.StoreDeletionMarks.RemoveRange(existing);
                continue;
            }

            var has = existing.Select(m => m.ObjectId).ToHashSet();
            foreach (var id in ids.Where(id => !has.Contains(id)))
                _context.StoreDeletionMarks.Add(new StoreDeletionMark
                {
                    CompanyId = companyId,
                    ObjectType = group.Key,
                    ObjectId = id,
                    CreatedByUserId = userId
                });
        }

        await _context.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int companyId, StoreBulkObjectType type, int id, CancellationToken ct)
    {
        try
        {
            switch (type)
            {
                case StoreBulkObjectType.Customers:
                    await RemoveAsync(_context.StoreCustomers.Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.Suppliers:
                    await RemoveAsync(_context.StoreSuppliers.Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.CashRegisters:
                    await RemoveAsync(_context.StoreCashRegisters.Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.ExpenseItems:
                    await RemoveAsync(_context.StoreExpenseItems.Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.Scales:
                    await RemoveAsync(_context.ScaleDevices.Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.Purchases:
                    await RemoveAsync(_context.StorePurchases.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.Transfers:
                    await RemoveAsync(_context.StoreTransfers.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.Inventories:
                    await RemoveAsync(_context.StoreInventories.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                case StoreBulkObjectType.Sales:
                    await RemoveCancelledSaleHistoryAsync(companyId, id, ct);
                    await RemoveAsync(_context.StoreSales.Include(x => x.Lines).Include(x => x.Payments)
                        .Where(x => x.CompanyId == companyId && x.Id == id), ct);
                    break;
                default:
                    throw new InvalidOperationException("This type is never deleted.");
            }

            _context.StoreDeletionMarks.RemoveRange(await _context.StoreDeletionMarks
                .Where(m => m.CompanyId == companyId && m.ObjectType == type && m.ObjectId == id)
                .ToListAsync(ct));

            // One save: the object, its history and its mark go together or not at all.
            await _context.SaveChangesAsync(ct);
        }
        catch
        {
            // Nothing half-removed may leak into the next item's save.
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task RemoveAsync<T>(IQueryable<T> query, CancellationToken ct) where T : class
    {
        var entity = await query.FirstOrDefaultAsync(ct);
        if (entity is not null)
            _context.Remove(entity);
    }

    /// <summary>
    /// A cancelled sale and its cancellation net to zero in stock, the customer's account and bonuses, so both sides
    /// of that history go with it.
    /// </summary>
    private async Task RemoveCancelledSaleHistoryAsync(int companyId, int id, CancellationToken ct)
    {
        const string document = "Sale";
        _context.RemoveRange(await _context.StoreStockMovements
            .Where(x => x.CompanyId == companyId && x.DocumentType == document && x.DocumentId == id).ToListAsync(ct));
        _context.RemoveRange(await _context.StoreLedgerEntries
            .Where(x => x.CompanyId == companyId && x.DocumentType == document && x.DocumentId == id).ToListAsync(ct));
        _context.RemoveRange(await _context.StoreBonusEntries
            .Where(x => x.CompanyId == companyId && x.DocumentType == document && x.DocumentId == id).ToListAsync(ct));
        _context.RemoveRange(await _context.StoreApprovalLogs
            .Where(x => x.CompanyId == companyId && x.DocumentType == document && x.DocumentId == id).ToListAsync(ct));
        _context.RemoveRange(await _context.StoreSerialEvents
            .Where(x => x.DocumentType == document && x.DocumentId == id && x.StoreSerialUnit.CompanyId == companyId).ToListAsync(ct));
    }
}
