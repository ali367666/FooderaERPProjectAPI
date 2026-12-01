using Application.Kitchen.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Repositories;

public class OrderLineRepository : IOrderLineRepository
{
    private readonly AppDbContext _context;

    public OrderLineRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(OrderLine orderLine, CancellationToken cancellationToken)
    {
        await _context.OrderLines.AddAsync(orderLine, cancellationToken);
    }

    public async Task<OrderLine?> GetByIdAsync(int id, int companyId, CancellationToken cancellationToken)
    {
        return await _context.OrderLines
            .Include(x => x.Order)
            .Include(x => x.MenuItem)
                .ThenInclude(x => x.SetComponents)
                    .ThenInclude(x => x.ComponentMenuItem)
            .FirstOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, cancellationToken);
    }

    public async Task<List<OrderLine>> GetByOrderIdAsync(int orderId, int companyId, CancellationToken cancellationToken)
    {
        return await _context.OrderLines
            .Include(x => x.MenuItem)
            .Where(x => x.OrderId == orderId && x.CompanyId == companyId)
            .ToListAsync(cancellationToken);
    }

    public void Update(OrderLine orderLine)
    {
        _context.OrderLines.Update(orderLine);
    }

    public void Delete(OrderLine orderLine)
    {
        _context.OrderLines.Remove(orderLine);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }
    public async Task<List<OrderLine>> GetKitchenLinesAsync(
    int companyId,
    int restaurantId,
    CancellationToken cancellationToken)
    {
        return await _context.OrderLines
            .Include(x => x.Order)
                .ThenInclude(o => o.Table)
            .Include(x => x.Order)
                .ThenInclude(o => o.Restaurant)
            .Include(x => x.Order)
                .ThenInclude(o => o.Waiter)
            .Include(x => x.MenuItem)
            .Where(x =>
                x.CompanyId == companyId &&
                x.Order.RestaurantId == restaurantId &&
                x.Order.Status != OrderStatus.Draft &&
                x.Order.HoldUntilUtc == null &&
                x.PreparationType == PreparationType.Kitchen &&
                x.Status != OrderLineStatus.Served &&
                x.Status != OrderLineStatus.Cancelled)
            .OrderBy(x => x.Order.OpenedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OrderLine>> GetKitchenLinesByCompanyAsync(
        int companyId,
        CancellationToken cancellationToken)
    {
        return await _context.OrderLines
            .Include(x => x.Order)
                .ThenInclude(o => o.Table)
            .Include(x => x.Order)
                .ThenInclude(o => o.Restaurant)
            .Include(x => x.Order)
                .ThenInclude(o => o.Waiter)
            .Include(x => x.MenuItem)
            .Where(x =>
                x.CompanyId == companyId &&
                x.Order.Status != OrderStatus.Draft &&
                x.Order.Status != OrderStatus.Cancelled &&
                x.Order.Status != OrderStatus.Served &&
                x.Order.Status != OrderStatus.Paid &&
                x.PreparationType == PreparationType.Kitchen &&
                x.Status != OrderLineStatus.Served &&
                x.Status != OrderLineStatus.Cancelled)
            .OrderBy(x => x.Order.OpenedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<OrderLine>> GetReadyKitchenLinesAsync(
        int companyId,
        int restaurantId,
        CancellationToken cancellationToken)
    {
        return await _context.OrderLines
            .Include(x => x.Order)
                .ThenInclude(o => o.Table)
            .Include(x => x.MenuItem)
            .Where(x =>
                x.CompanyId == companyId &&
                x.Order.RestaurantId == restaurantId &&
                x.PreparationType == PreparationType.Kitchen &&
                x.Status == OrderLineStatus.Ready)
            .OrderBy(x => x.Order.OpenedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<KitchenCards> GetKitchenCardsAsync(int companyId, int? restaurantId, DateTime todayFromUtc, CancellationToken ct)
    {
        var kitchen = _context.OrderLines.AsNoTracking()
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
}