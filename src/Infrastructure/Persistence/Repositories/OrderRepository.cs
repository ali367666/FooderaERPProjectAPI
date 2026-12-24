using Application.Orders.Dtos.Response;
using Domain.Enums;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class OrderRepository : IOrderRepository
{
    private readonly AppDbContext _context;

    public OrderRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Order order, CancellationToken cancellationToken)
    {
        await _context.Orders.AddAsync(order, cancellationToken);
    }

    public async Task<Order?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Orders
            .Include(x => x.Restaurant)
            .Include(x => x.Table)
                .ThenInclude(x => x!.Section)
            .Include(x => x.BanquetTables).ThenInclude(b => b.Table)
            .Include(x => x.Waiter)
            .Include(x => x.ProcessedByUser)
            .Include(x => x.Counterparty)
            .Include(x => x.BankCounterparty)
            .Include(x => x.DeliveryDriverEmployee)
            .Include(x => x.Lines)
                .ThenInclude(x => x.MenuItem)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<List<int>> ClaimKitchenLinesAsync(IReadOnlyCollection<int> lineIds, DateTime at, CancellationToken cancellationToken)
    {
        if (lineIds.Count == 0) return new();

        // Only lines still unsent are updated, so a second OK pressed at the same moment claims nothing.
        await _context.OrderLines
            .Where(l => lineIds.Contains(l.Id) && l.KitchenPrintedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.KitchenPrintedAt, at), cancellationToken);

        return await _context.OrderLines.AsNoTracking()
            .Where(l => lineIds.Contains(l.Id) && l.KitchenPrintedAt == at)
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task ReleaseKitchenLinesAsync(IReadOnlyCollection<int> lineIds, CancellationToken cancellationToken)
    {
        if (lineIds.Count == 0) return;
        await _context.OrderLines
            .Where(l => lineIds.Contains(l.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.KitchenPrintedAt, (DateTime?)null), cancellationToken);
    }

    public async Task<List<Application.Orders.Dtos.Response.ReceiptListItem>> GetReceiptsAsync(
        int companyId, int? restaurantId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken)
    {
        var rows = await _context.Orders.AsNoTracking()
            .Where(x => x.CompanyId == companyId
                && x.IsPaid
                && x.PaidAt != null && x.PaidAt >= fromUtc && x.PaidAt < toUtcExclusive
                && (restaurantId == null || x.RestaurantId == restaurantId))
            .OrderByDescending(x => x.PaidAt)
            .Select(x => new
            {
                x.Id,
                x.OrderNumber,
                x.ReceiptNumber,
                x.RestaurantId,
                RestaurantName = x.Restaurant != null ? x.Restaurant.Name : null,
                TableName = x.Table != null ? x.Table.Name : null,
                WaiterFirst = x.Waiter != null ? x.Waiter.FirstName : null,
                WaiterLast = x.Waiter != null ? x.Waiter.LastName : null,
                PaidAt = x.PaidAt!.Value,
                x.PaymentMethod,
                x.DiscountAmount,
                x.TotalAmount,
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new Application.Orders.Dtos.Response.ReceiptListItem
        {
            Id = r.Id,
            OrderNumber = r.OrderNumber,
            ReceiptNumber = r.ReceiptNumber,
            RestaurantId = r.RestaurantId,
            RestaurantName = r.RestaurantName,
            TableName = r.TableName,
            WaiterName = r.WaiterFirst is null ? null : $"{r.WaiterFirst} {r.WaiterLast}".Trim(),
            PaidAt = r.PaidAt,
            PaymentMethod = r.PaymentMethod?.ToString(),
            DiscountAmount = r.DiscountAmount,
            TotalAmount = r.TotalAmount,
        }).ToList();
    }

    private IQueryable<Order> Filtered(int companyId, Application.Order.Models.OrderListFilter? filter)
    {
        var query = _context.Orders.Where(x => x.CompanyId == companyId);

        if (filter?.Statuses is { Count: > 0 })
        {
            var statusList = filter.Statuses.ToList();
            query = query.Where(x => statusList.Contains(x.Status));
        }

        if (filter?.ExcludeFinished == true)
            query = query.Where(x => x.Status != Domain.Enums.OrderStatus.Paid && x.Status != Domain.Enums.OrderStatus.Cancelled);

        if (filter?.TableType is { } tableType)
            query = query.Where(x => x.Table != null && x.Table.Type == tableType);

        if (filter?.RestaurantId is { } restaurantId)
            query = query.Where(x => x.RestaurantId == restaurantId);

        // A period keeps the receipts paid inside it.
        if (filter?.PaidFromUtc is { } paidFrom && filter.PaidToUtc is { } paidTo)
            query = query.Where(x => x.PaidAt != null && x.PaidAt >= paidFrom && x.PaidAt < paidTo);

        if (filter?.OpenedFromUtc is { } openedFrom)
            query = query.Where(x => x.OpenedAt >= openedFrom);

        if (filter?.OpenedToUtc is { } openedTo)
            query = query.Where(x => x.OpenedAt <= openedTo);

        return query;
    }

    /// <summary>The order with everything the list rows and cards read. Tracked, because the totals repair of the handlers saves.</summary>
    private static IQueryable<Order> WithDetails(IQueryable<Order> query)
        => query
            .Include(x => x.Restaurant)
            .Include(x => x.Table)
            .Include(x => x.BanquetTables).ThenInclude(b => b.Table)
            .Include(x => x.Waiter)
            .Include(x => x.ProcessedByUser)
            .Include(x => x.Counterparty)
            .Include(x => x.DeliveryDriverEmployee)
            .Include(x => x.Lines)
                .ThenInclude(x => x.MenuItem);

    public async Task<List<Order>> GetAllAsync(int companyId, Application.Order.Models.OrderListFilter? filter, CancellationToken cancellationToken)
    {
        return await WithDetails(Filtered(companyId, filter))
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<Order> Items, int Total)> GetPageAsync(
        int companyId,
        Application.Order.Models.OrderListFilter? filter,
        DateTime? openedFromUtc,
        DateTime? openedToUtc,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = Filtered(companyId, filter);
        if (openedFromUtc is { } from)
            query = query.Where(x => x.OpenedAt >= from);
        if (openedToUtc is { } to)
            query = query.Where(x => x.OpenedAt <= to);

        var total = await query.CountAsync(cancellationToken);

        // The page of ids first, then the details of just those orders: skipping and taking over the joined lines would cut orders in half.
        var ids = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Skip(skip)
            .Take(take)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        // The order rows with their one-to-one parts in a single query; the lines and banquet tables each in their own, keyed by order id.
        // (A split query would repeat the whole chain of joins above for every collection, which was the slowest thing in the list.)
        var orders = await _context.Orders.AsNoTracking()
            .Include(x => x.Restaurant)
            .Include(x => x.Table)
            .Include(x => x.Waiter)
            .Include(x => x.ProcessedByUser)
            .Include(x => x.Counterparty)
            .Include(x => x.DeliveryDriverEmployee)
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);

        var lines = (await _context.OrderLines.AsNoTracking()
                .Include(x => x.MenuItem)
                .Where(x => ids.Contains(x.OrderId))
                .ToListAsync(cancellationToken))
            .ToLookup(x => x.OrderId);
        var banquetTables = (await _context.Set<OrderTable>().AsNoTracking()
                .Include(x => x.Table)
                .Where(x => ids.Contains(x.OrderId))
                .ToListAsync(cancellationToken))
            .ToLookup(x => x.OrderId);
        foreach (var order in orders)
        {
            order.Lines = lines[order.Id].ToList();
            order.BanquetTables = banquetTables[order.Id].ToList();
        }

        var position = ids.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        return (orders.OrderBy(o => position[o.Id]).ToList(), total);
    }

    public async Task RepairTotalsAsync(IReadOnlyCollection<int> orderIds, CancellationToken cancellationToken)
    {
        var ids = orderIds.ToList();
        var orders = await _context.Orders.Include(x => x.Lines).Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        if (Application.Orders.Mapping.OrderTotalsRepair.Apply(orders))
            await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<Order>> GetPaidBetweenAsync(int companyId, int restaurantId, DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        return await _context.Orders
            .Include(x => x.Lines)
            .Where(x => x.CompanyId == companyId
                && x.RestaurantId == restaurantId
                && x.IsPaid
                && x.PaidAt != null
                && x.PaidAt >= from
                && x.PaidAt <= to)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Order>> GetActiveForTablesAsync(int companyId, IReadOnlyCollection<int> tableIds, CancellationToken cancellationToken)
    {
        var ids = tableIds.ToList();
        return await _context.Orders
            .AsNoTracking()
            .Include(x => x.Waiter)
            .Include(x => x.Counterparty)
            .Include(x => x.BanquetTables)
            .Where(x => x.CompanyId == companyId
                && (ids.Contains(x.TableId) || x.BanquetTables.Any(b => ids.Contains(b.TableId)))
                && x.Status != Domain.Enums.OrderStatus.Paid
                && x.Status != Domain.Enums.OrderStatus.Cancelled)
            .OrderByDescending(x => x.OpenedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasOpenOrderForTableAsync(int tableId, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Orders.AnyAsync(x =>
            (x.TableId == tableId || x.BanquetTables.Any(b => b.TableId == tableId)) &&
            x.CompanyId == companyId &&
            x.Status != Domain.Enums.OrderStatus.Paid &&
            x.Status != Domain.Enums.OrderStatus.Cancelled,
            cancellationToken);
    }

    public async Task<HashSet<int>> GetTableIdsWithOpenOrderAsync(
        IReadOnlyCollection<int> tableIds, int companyId, CancellationToken cancellationToken)
    {
        if (tableIds.Count == 0)
            return new HashSet<int>();

        var ids = tableIds.ToList();
        var open = await _context.Orders.AsNoTracking()
            .Where(x => x.CompanyId == companyId
                && x.Status != Domain.Enums.OrderStatus.Paid
                && x.Status != Domain.Enums.OrderStatus.Cancelled
                && (ids.Contains(x.TableId) || x.BanquetTables.Any(b => ids.Contains(b.TableId))))
            .Select(x => new { x.TableId, Banquet = x.BanquetTables.Select(b => b.TableId).ToList() })
            .ToListAsync(cancellationToken);

        var busy = new HashSet<int>();
        foreach (var o in open)
        {
            busy.Add(o.TableId);
            busy.UnionWith(o.Banquet);
        }
        busy.IntersectWith(ids);
        return busy;
    }

    public async Task<bool> ExistsByOrderNumberAsync(string orderNumber, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Orders.AnyAsync(x =>
            x.OrderNumber == orderNumber &&
            x.CompanyId == companyId,
            cancellationToken);
    }

    public void Update(Order order)
    {
        _context.Orders.Update(order);
    }

    public void Delete(Order order)
    {
        _context.Orders.Remove(order);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<Order?> GetByIdWithLinesAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.Orders
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<Order?> GetByIdWithLinesAsync(int id, CancellationToken cancellationToken)
    {
        return await _context.Orders
            .Include(x => x.Lines)
                .ThenInclude(x => x.MenuItem)
            .Include(x => x.Restaurant)
            .Include(x => x.Table)
            .Include(x => x.Waiter)
            .Include(x => x.DeliveryDriverEmployee)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<OrderCards> GetCardsAsync(int companyId, int? restaurantId, DateTime todayFromUtc, CancellationToken ct)
    {
        var orders = _context.Orders.AsNoTracking()
            .Where(o => o.CompanyId == companyId && (restaurantId == null || o.RestaurantId == restaurantId)
                && o.Status != OrderStatus.Cancelled);
        var paid = orders.Where(o => o.IsPaid && o.PaidAt >= todayFromUtc);

        return new OrderCards(
            await orders.CountAsync(o => o.OpenedAt >= todayFromUtc, ct),
            await orders.CountAsync(o => !o.IsPaid && o.Status != OrderStatus.Paid, ct),
            await paid.CountAsync(ct),
            await paid.SumAsync(o => o.TotalAmount, ct));
    }
}