using Application.BackOffice;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class FloorCardsRepository : IFloorCardsRepository
{
    private readonly AppDbContext _db;

    public FloorCardsRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<TableCards> TablesAsync(int companyId, int? restaurantId, RestaurantTableType? type, CancellationToken ct)
    {
        var tables = await _db.RestaurantTables.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.IsActive
                && (restaurantId == null || t.RestaurantId == restaurantId)
                && (type != null ? t.Type == type : t.Type == RestaurantTableType.Masa || t.Type == RestaurantTableType.Kabinet))
            .Select(t => new { t.Id, t.IsOccupied, t.Capacity, t.HourlyRate })
            .ToListAsync(ct);
        var ids = tables.Select(t => t.Id).ToList();
        var open = await _db.Orders.AsNoTracking()
            .Where(o => o.CompanyId == companyId && ids.Contains(o.TableId) && !o.IsPaid
                && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Paid && o.Status != OrderStatus.Draft)
            .SumAsync(o => o.TotalAmount, ct);
        var rates = tables.Where(t => t.HourlyRate > 0).Select(t => t.HourlyRate!.Value).ToList();

        return new TableCards(
            tables.Count,
            tables.Count(t => !t.IsOccupied),
            tables.Count(t => t.IsOccupied),
            tables.Sum(t => t.Capacity),
            open,
            rates.Count == 0 ? 0 : Math.Round(rates.Average(), 2, MidpointRounding.AwayFromZero));
    }

    public async Task<ReservationCards> ReservationsAsync(int companyId, int? restaurantId, DateTime date, CancellationToken ct)
    {
        var next = date.AddDays(1);
        var rows = await _db.Reservations.AsNoTracking()
            .Where(r => r.CompanyId == companyId && (restaurantId == null || r.RestaurantId == restaurantId)
                && r.ReservationDate >= date && r.ReservationDate < next && r.Status != ReservationStatus.Cancelled)
            .Select(r => new { r.GuestCount, r.IsBanquet, r.Status })
            .ToListAsync(ct);

        return new ReservationCards(
            rows.Count,
            rows.Where(r => r.Status != ReservationStatus.NoShow).Sum(r => r.GuestCount),
            rows.Count(r => r.IsBanquet),
            rows.Count(r => r.Status is ReservationStatus.Seated or ReservationStatus.Completed));
    }

    public async Task<DiscountCards> DiscountsAsync(int companyId, DateTime today, DateTime monthFromUtc, CancellationToken ct)
    {
        var active = await _db.Discounts.AsNoTracking()
            .Where(d => d.CompanyId == companyId && d.IsActive && d.EndDate >= today
                && (d.MaxUsageCount == null || d.UsedCount < d.MaxUsageCount))
            .Select(d => new { d.Code, HasHours = d.StartTime != null })
            .ToListAsync(ct);
        var used = await _db.Orders.CountAsync(o => o.CompanyId == companyId && o.DiscountId != null
            && o.Status != OrderStatus.Cancelled && o.OpenedAt >= monthFromUtc, ct);

        return new DiscountCards(active.Count, active.Count(d => d.Code != ""), active.Count(d => d.HasHours), used);
    }

    public async Task<OrderCards> OrdersAsync(int companyId, int? restaurantId, DateTime todayFromUtc, CancellationToken ct)
    {
        var orders = _db.Orders.AsNoTracking()
            .Where(o => o.CompanyId == companyId && (restaurantId == null || o.RestaurantId == restaurantId)
                && o.Status != OrderStatus.Cancelled);
        var paid = orders.Where(o => o.IsPaid && o.PaidAt >= todayFromUtc);

        return new OrderCards(
            await orders.CountAsync(o => o.OpenedAt >= todayFromUtc, ct),
            await orders.CountAsync(o => !o.IsPaid && o.Status != OrderStatus.Paid, ct),
            await paid.CountAsync(ct),
            await paid.SumAsync(o => o.TotalAmount, ct));
    }

    public async Task<KitchenCards> KitchenAsync(int companyId, int? restaurantId, DateTime todayFromUtc, CancellationToken ct)
    {
        var kitchen = _db.OrderLines.AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.PreparationType == PreparationType.Kitchen
                && l.Status != OrderLineStatus.Cancelled
                && (restaurantId == null || l.Order.RestaurantId == restaurantId));
        // The same orders the kitchen screen lists.
        var active = await kitchen
            .Where(l => l.Order.Status != OrderStatus.Draft && l.Order.Status != OrderStatus.Cancelled
                && l.Order.Status != OrderStatus.Served && l.Order.Status != OrderStatus.Paid
                && (l.Status == OrderLineStatus.Pending || l.Status == OrderLineStatus.InPreparation))
            .Select(l => new { l.OrderId, l.Status })
            .ToListAsync(ct);
        var ready = await kitchen
            .Where(l => l.KitchenReadyAtUtc >= todayFromUtc)
            .Select(l => new { l.OrderId, l.KitchenStartedAtUtc, l.KitchenReadyAtUtc })
            .ToListAsync(ct);

        var unfinished = active.Select(l => l.OrderId).ToHashSet();
        var minutes = ready
            .Where(l => l.KitchenStartedAtUtc != null)
            .Select(l => (l.KitchenReadyAtUtc!.Value - l.KitchenStartedAtUtc!.Value).TotalMinutes)
            .ToList();

        return new KitchenCards(
            active.Where(l => l.Status == OrderLineStatus.Pending).Select(l => l.OrderId).Distinct().Count(),
            active.Where(l => l.Status == OrderLineStatus.InPreparation).Select(l => l.OrderId).Distinct().Count(),
            minutes.Count == 0 ? null : (int)Math.Round(minutes.Average()),
            ready.Select(l => l.OrderId).Distinct().Count(id => !unfinished.Contains(id)));
    }

    public async Task<BranchCards> BranchesAsync(int companyId, CancellationToken ct)
    {
        var branches = _db.Restaurants.AsNoTracking().Where(r => r.CompanyId == companyId);
        var views = await _db.QrMenuScans.CountAsync(s => s.Restaurant.CompanyId == companyId, ct);
        var settings = await _db.CompanySettings.AsNoTracking().FirstOrDefaultAsync(s => s.CompanyId == companyId, ct);

        return new BranchCards(
            await branches.CountAsync(ct),
            await branches.CountAsync(r => r.IsActive, ct),
            views,
            settings is null ? 0 : CountModules(settings));
    }

    public async Task<QrMenuCards> QrMenuAsync(int companyId, DateTime monthFromUtc, CancellationToken ct)
        => new(
            await _db.PublicMenuSnapshots.CountAsync(s => s.Restaurant.CompanyId == companyId, ct),
            await _db.QrMenuScans.CountAsync(s => s.Restaurant.CompanyId == companyId && s.ScannedAtUtc >= monthFromUtc, ct),
            await _db.RestaurantTables.CountAsync(t => t.CompanyId == companyId && t.IsActive && t.QrToken != null, ct));

    public async Task<Dictionary<int, (int Modules, int Views)>> BranchFiguresAsync(
        IReadOnlyCollection<int> restaurantIds, CancellationToken ct)
    {
        var branches = await _db.Restaurants.AsNoTracking()
            .Where(r => restaurantIds.Contains(r.Id))
            .Select(r => new { r.Id, r.CompanyId })
            .ToListAsync(ct);
        var companyIds = branches.Select(b => b.CompanyId).Distinct().ToList();
        var company = await _db.CompanySettings.AsNoTracking()
            .Where(s => companyIds.Contains(s.CompanyId))
            .ToListAsync(ct);
        var own = await _db.RestaurantSettings.AsNoTracking()
            .Where(s => restaurantIds.Contains(s.RestaurantId))
            .ToListAsync(ct);
        var views = await _db.QrMenuScans.AsNoTracking()
            .Where(s => restaurantIds.Contains(s.RestaurantId))
            .GroupBy(s => s.RestaurantId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return branches.ToDictionary(b => b.Id, b =>
        {
            var shared = company.FirstOrDefault(s => s.CompanyId == b.CompanyId);
            // Only in a "complex" company does a branch choose its own modules.
            var branch = shared?.ModuleKompleks == true ? own.FirstOrDefault(s => s.RestaurantId == b.Id) : null;
            var modules = branch is not null ? CountModules(branch) : shared is null ? 0 : CountModules(shared);
            return (modules, views.GetValueOrDefault(b.Id));
        });
    }

    /// <summary>The number of "Module..." switches that are on.</summary>
    private static int CountModules(object settings)
        => settings.GetType().GetProperties()
            .Count(p => p.PropertyType == typeof(bool) && p.Name.StartsWith("Module", StringComparison.Ordinal)
                && (bool)p.GetValue(settings)!);
}
