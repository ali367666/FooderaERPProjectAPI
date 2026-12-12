using System.Linq.Expressions;
using Application.Analytics;
using Application.Analytics.Dtos;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>Reads the facts of a stretch of time from the database and splits them by business day.</summary>
internal static class SalesFactsLoader
{
    /// <summary>
    /// The facts of everything paid (or cancelled, returned) in [from, to), one entry per business day that has anything. Reading a
    /// whole run of days at once costs a handful of queries, however many days it is.
    /// </summary>
    public static async Task<SortedDictionary<DateTime, SalesFacts>> LoadByDayAsync(
        AppDbContext context, int companyId, int? restaurantId, DateTime from, DateTime to, TimeSpan dayStart,
        CancellationToken cancellationToken)
    {
        var days = new SortedDictionary<DateTime, SalesFacts>();
        SalesFacts Day(DateTime utc)
        {
            var day = SalesReportMath.BusinessDay(utc, dayStart);
            if (!days.TryGetValue(day, out var facts))
                days[day] = facts = new SalesFacts();
            return facts;
        }

        Expression<Func<Order, bool>> inPeriod = o => o.CompanyId == companyId && o.IsPaid && o.PaidAt != null
            && o.PaidAt >= from && o.PaidAt < to && (restaurantId == null || o.RestaurantId == restaurantId);

        var orders = await context.Orders.AsNoTracking().Where(inPeriod)
            .Select(o => new
            {
                o.Id,
                o.TotalAmount,
                o.DiscountAmount,
                o.PaymentMethod,
                o.WaiterId,
                o.ServiceChargeAmount,
                o.TableId,
                o.OrderNumber,
                o.ReceiptNumber,
                o.GuestCount,
                o.OpenedAt,
                o.PaidAt,
                o.BankCounterpartyId,
            })
            .ToListAsync(cancellationToken);

        var payments = (await context.OrderPayments.AsNoTracking()
                .Where(p => context.Orders.Where(inPeriod).Any(o => o.Id == p.OrderId))
                .Select(p => new { p.OrderId, p.Method, p.BankCounterpartyId, Amount = p.Amount + (p.ServiceChargeAmount ?? 0) })
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.OrderId);

        var orderDay = new Dictionary<int, SalesFacts>();
        foreach (var o in orders)
        {
            var parts = payments[o.Id].ToList();

            // A bill paid in parts counts each part under its own method; a bill paid in one go is all one method.
            var split = parts.Select(p => (p.Method, p.Amount)).ToList();
            if (split.Count == 0 && o.PaymentMethod is { } single)
                split.Add((single, o.TotalAmount));
            decimal Sum(PaymentMethod m) => split.Where(p => p.Method == m).Sum(p => p.Amount);

            var banks = parts.Where(p => p.Method == PaymentMethod.Card).Select(p => p.BankCounterpartyId).ToList();
            var bankRows = parts.Where(p => p.Method == PaymentMethod.Card)
                .Select(p => new BankRowFact { BankId = p.BankCounterpartyId, Amount = p.Amount }).ToList();
            if (parts.Count == 0 && o.PaymentMethod == PaymentMethod.Card)
            {
                banks.Add(o.BankCounterpartyId);
                bankRows.Add(new BankRowFact { BankId = o.BankCounterpartyId, Amount = o.TotalAmount });
            }

            var facts = Day(o.PaidAt!.Value);
            orderDay[o.Id] = facts;
            facts.Orders.Add(new PaidOrderFact
            {
                Id = o.Id,
                TotalAmount = o.TotalAmount,
                DiscountAmount = o.DiscountAmount,
                PaymentMethod = o.PaymentMethod,
                WaiterId = o.WaiterId,
                ServiceChargeAmount = o.ServiceChargeAmount,
                TableId = o.TableId,
                OrderNumber = o.OrderNumber,
                ReceiptNumber = o.ReceiptNumber,
                GuestCount = o.GuestCount,
                OpenedAt = o.OpenedAt,
                PaidAt = o.PaidAt,
                Cash = Sum(PaymentMethod.Cash),
                Card = Sum(PaymentMethod.Card),
                Credit = Sum(PaymentMethod.Credit),
                BankIds = banks,
            });
            facts.BankRows.AddRange(bankRows);
        }

        var lines = await context.OrderLines.AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.Status != OrderLineStatus.Cancelled
                && context.Orders.Where(inPeriod).Any(o => o.Id == l.OrderId))
            .Select(l => new
            {
                l.OrderId,
                l.MenuItemId,
                CategoryId = l.MenuItem.MenuCategoryId,
                l.Quantity,
                l.LineTotal,
                l.IsGift,
                l.UnitPrice,
                l.GiftedAtUtc,
                l.GiftedByUserId,
            })
            .ToListAsync(cancellationToken);

        foreach (var perDay in lines.Where(l => orderDay.ContainsKey(l.OrderId)).GroupBy(l => orderDay[l.OrderId]))
        {
            var facts = perDay.Key;
            facts.Products = perDay.GroupBy(l => l.MenuItemId)
                .Select(g => new ProductFact { MenuItemId = g.Key, Quantity = g.Sum(x => x.Quantity), Revenue = g.Sum(x => x.LineTotal) })
                .ToList();
            facts.Categories = perDay.GroupBy(l => l.CategoryId)
                .Select(g => new CategoryFact { CategoryId = g.Key, Quantity = g.Sum(x => x.Quantity), Revenue = g.Sum(x => x.LineTotal) })
                .ToList();
            facts.Gifts = perDay.Where(l => l.IsGift)
                .Select(l => new GiftFact
                {
                    OrderId = l.OrderId,
                    MenuItemId = l.MenuItemId,
                    Quantity = l.Quantity,
                    UnitPrice = l.UnitPrice,
                    GiftedAtUtc = l.GiftedAtUtc,
                    GiftedByUserId = l.GiftedByUserId,
                })
                .ToList();
        }

        var cancellations = await context.OrderCancellations.AsNoTracking()
            .Where(c => c.CompanyId == companyId && c.CreatedAtUtc >= from && c.CreatedAtUtc < to
                && (restaurantId == null || c.RestaurantId == restaurantId))
            .Select(c => new SalesReportCancellationDto
            {
                OrderId = c.OrderId,
                CancelledAt = c.CreatedAtUtc,
                TableName = c.TableName,
                OrderNumber = c.ReceiptNumber ?? c.OrderNumber,
                IsWholeOrder = c.IsWholeOrder,
                MenuItemName = c.MenuItemName,
                Quantity = c.Quantity,
                Amount = c.Amount,
                Reason = c.Reason,
                Note = c.Note,
                BeforeKitchen = c.BeforeKitchen,
                CancelledBy = c.CancelledByName,
            })
            .ToListAsync(cancellationToken);
        foreach (var c in cancellations)
            Day(c.CancelledAt).Cancellations.Add(c);

        var returns = await context.SaleReturns.AsNoTracking()
            .Where(r => r.CompanyId == companyId && r.CreatedAtUtc >= from && r.CreatedAtUtc < to
                && (restaurantId == null || r.RestaurantId == restaurantId))
            .Select(r => new { r.CreatedAtUtc, r.PaymentMethod, r.TotalAmount })
            .ToListAsync(cancellationToken);
        foreach (var r in returns)
            Day(r.CreatedAtUtc).Returns.Add(new ReturnFact { PaymentMethod = r.PaymentMethod, TotalAmount = r.TotalAmount });

        var returnedLines = await context.SaleReturnLines.AsNoTracking()
            .Where(l => l.SaleReturn.CompanyId == companyId
                && l.SaleReturn.CreatedAtUtc >= from && l.SaleReturn.CreatedAtUtc < to
                && (restaurantId == null || l.SaleReturn.RestaurantId == restaurantId))
            .Select(l => new { l.SaleReturn.CreatedAtUtc, l.MenuItemId, l.Quantity, l.Amount })
            .ToListAsync(cancellationToken);
        foreach (var perDay in returnedLines.GroupBy(l => SalesReportMath.BusinessDay(l.CreatedAtUtc, dayStart)))
        {
            var facts = Day(perDay.First().CreatedAtUtc);
            facts.ReturnedProducts = perDay.GroupBy(l => l.MenuItemId)
                .Select(g => new ReturnedProductFact { MenuItemId = g.Key, Quantity = g.Sum(x => x.Quantity), Amount = g.Sum(x => x.Amount) })
                .ToList();
        }

        return days;
    }
}
