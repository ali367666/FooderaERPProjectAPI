using Domain.Enums;
using Application.CashMovement.Models;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class CashMovementRepository : ICashMovementRepository
{
    private readonly AppDbContext _context;

    public CashMovementRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(CashMovement movement, CancellationToken cancellationToken)
    {
        await _context.CashMovements.AddAsync(movement, cancellationToken);
    }

    public async Task<List<CashMovement>> GetAllByRestaurantAsync(
        int companyId, int restaurantId, DateTime from, DateTime to, CancellationToken cancellationToken)
    {
        return await _context.CashMovements
            .Include(x => x.CreatedByUser)
            .Where(x => x.CompanyId == companyId && x.RestaurantId == restaurantId
                && x.CreatedAtUtc >= from && x.CreatedAtUtc < to)
            .OrderByDescending(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<TillTotals> GetTillTotalsAsync(
        int companyId, int restaurantId, DateTime fromUtc, CancellationToken cancellationToken)
    {
        var orders = await _context.Orders.AsNoTracking()
            .Where(o => o.CompanyId == companyId && o.RestaurantId == restaurantId && o.IsPaid && o.PaidAt >= fromUtc)
            .Select(o => new { o.Id, o.PaymentMethod, o.TotalAmount })
            .ToListAsync(cancellationToken);
        var split = await OrderPaymentSplit.ComputeAsync(
            _context, orders.Select(o => (o.Id, o.PaymentMethod, o.TotalAmount)).ToList(), cancellationToken);
        var movements = await _context.CashMovements.AsNoTracking()
            .Where(m => m.CompanyId == companyId && m.RestaurantId == restaurantId && m.CreatedAtUtc >= fromUtc)
            .Select(m => new { m.Type, m.Amount })
            .ToListAsync(cancellationToken);

        return new TillTotals(
            split.Values.Sum(s => s.Cash),
            split.Values.Sum(s => s.Card),
            split.Values.Sum(s => s.Credit),
            orders.Count,
            movements.Where(m => m.Type == CashMovementType.Deposit).Sum(m => m.Amount),
            movements.Where(m => m.Type == CashMovementType.Withdrawal).Sum(m => m.Amount));
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => _context.SaveChangesAsync(cancellationToken);
}
