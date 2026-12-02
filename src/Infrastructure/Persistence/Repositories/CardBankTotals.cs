using Application.Shift.Dtos;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

internal static class CardBankTotals
{
    public const string NoBank = "Bank göstərilməyib";

    /// <summary>For each order paid (partly) by card: the bank name(s) the card part went through, joined with ", ".</summary>
    public static async Task<Dictionary<int, string>> NamesByOrderAsync(
        AppDbContext context,
        IReadOnlyCollection<int> orderIds,
        CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0)
            return new();

        var ids = orderIds.ToList();
        var parts = await context.OrderPayments.AsNoTracking()
            .Where(p => ids.Contains(p.OrderId) && p.Method == PaymentMethod.Card)
            .Select(p => new { p.OrderId, p.BankCounterpartyId })
            .ToListAsync(cancellationToken);
        var withParts = context.OrderPayments.Where(p => ids.Contains(p.OrderId)).Select(p => p.OrderId);
        var singles = await context.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.Id) && o.PaymentMethod == PaymentMethod.Card && !withParts.Contains(o.Id))
            .Select(o => new { OrderId = o.Id, o.BankCounterpartyId })
            .ToListAsync(cancellationToken);

        var rows = parts.Concat(singles).ToList();
        var bankIds = rows.Where(r => r.BankCounterpartyId != null).Select(r => r.BankCounterpartyId!.Value).Distinct().ToList();
        var names = await context.Counterparties.AsNoTracking()
            .Where(c => bankIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        return rows
            .GroupBy(r => r.OrderId)
            .ToDictionary(
                g => g.Key,
                g => string.Join(", ", g
                    .Select(r => r.BankCounterpartyId is { } id && names.TryGetValue(id, out var name) ? name : NoBank)
                    .Distinct()));
    }

    public static async Task<List<ZReportBankBreakdown>> ComputeAsync(
        AppDbContext context,
        IReadOnlyCollection<int> orderIds,
        CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0)
            return new();

        var ids = orderIds.ToList();

        var parts = await context.OrderPayments.AsNoTracking()
            .Where(p => ids.Contains(p.OrderId) && p.Method == PaymentMethod.Card)
            .Select(p => new { p.BankCounterpartyId, Amount = p.Amount + (p.ServiceChargeAmount ?? 0) })
            .ToListAsync(cancellationToken);

        var withParts = context.OrderPayments.Where(p => ids.Contains(p.OrderId)).Select(p => p.OrderId);
        var singles = await context.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.Id)
                && o.PaymentMethod == PaymentMethod.Card
                && !withParts.Contains(o.Id))
            .Select(o => new { o.BankCounterpartyId, Amount = o.TotalAmount })
            .ToListAsync(cancellationToken);

        var rows = parts.Concat(singles).ToList();
        var bankIds = rows.Where(r => r.BankCounterpartyId != null).Select(r => r.BankCounterpartyId!.Value).Distinct().ToList();
        var names = await context.Counterparties.AsNoTracking()
            .Where(c => bankIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);

        return rows
            .GroupBy(r => r.BankCounterpartyId is { } id && names.TryGetValue(id, out var name) ? name : NoBank)
            .Select(g => new ZReportBankBreakdown
            {
                BankName = g.Key,
                PaymentCount = g.Count(),
                TotalAmount = g.Sum(r => r.Amount)
            })
            .OrderByDescending(x => x.TotalAmount)
            .ToList();
    }
}
