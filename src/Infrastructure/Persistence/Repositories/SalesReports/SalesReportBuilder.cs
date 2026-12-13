using Application.Analytics;
using Application.Analytics.Dtos;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>
/// Makes the sales report out of facts: the same figures, the same rounding and the same order as reading everything from the
/// orders directly. Names (items, waiters, tables, banks) are read fresh here, so renaming never leaves an old name in the facts.
/// </summary>
internal sealed class SalesReportBuilder
{
    private readonly AppDbContext _context;

    public SalesReportBuilder(AppDbContext context)
    {
        _context = context;
    }

    public async Task<SalesReportResponse> BuildAsync(
        int companyId, DateTime from, DateTime to, int? restaurantId, TimeSpan dayStart,
        SalesFacts facts, SalesFacts previousFacts, DateTime now, CancellationToken cancellationToken)
    {
        var names = await ReadNamesAsync(facts, cancellationToken);
        var orders = facts.Orders;
        var orderById = orders.ToDictionary(o => o.Id);

        string WaiterName(int id) => names.Waiters.GetValueOrDefault(id) ?? "Naməlum";
        string TableName(int id) => names.Tables.GetValueOrDefault(id) ?? "";

        var bankNameOf = (int? id) => id is { } bank && names.Banks.TryGetValue(bank, out var name) ? name : CardBankTotals.NoBank;

        var products = facts.Products
            .Select(p => new SalesReportProductLineDto
            {
                MenuItemId = p.MenuItemId,
                Name = names.MenuItems[p.MenuItemId],
                Quantity = p.Quantity,
                Revenue = p.Revenue,
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        var categories = facts.Categories
            .Select(c =>
            {
                var category = names.Categories[c.CategoryId];
                return new SalesReportCategoryLineDto
                {
                    CategoryId = c.CategoryId,
                    CategoryName = category.Name,
                    ImageUrl = category.ImageUrl,
                    Quantity = c.Quantity,
                    Revenue = c.Revenue,
                };
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        var waiters = orders
            .GroupBy(o => new { o.WaiterId, WaiterName = WaiterName(o.WaiterId) })
            .Select(g => new SalesReportWaiterLineDto
            {
                WaiterId = g.Key.WaiterId,
                WaiterName = g.Key.WaiterName,
                OrderCount = g.Count(),
                Revenue = g.Sum(o => o.TotalAmount),
                ServiceCharge = g.Sum(o => o.ServiceChargeAmount ?? 0),
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        var receipts = orders
            .Select(o =>
            {
                var tableName = TableName(o.TableId);
                return new SalesReportReceiptDto
                {
                    OrderId = o.Id,
                    OrderNumber = o.OrderNumber,
                    ReceiptNumber = o.ReceiptNumber,
                    TableId = o.TableId,
                    TableName = string.IsNullOrEmpty(tableName) ? $"#{o.TableId}" : tableName,
                    WaiterName = WaiterName(o.WaiterId),
                    GuestCount = o.GuestCount,
                    OpenedAt = o.OpenedAt,
                    PaidAt = o.PaidAt,
                    PaymentMethod = o.PaymentMethod?.ToString(),
                    Amount = o.TotalAmount,
                    DiscountAmount = o.DiscountAmount,
                    ServiceCharge = o.ServiceChargeAmount ?? 0,
                    CashAmount = o.Cash,
                    CardAmount = o.Card,
                    CreditAmount = o.Credit,
                    BankName = o.BankIds.Count == 0 ? null : string.Join(", ", o.BankIds.Select(bankNameOf).Distinct()),
                };
            })
            .OrderByDescending(r => r.PaidAt)
            .ToList();

        var tables = receipts
            .GroupBy(r => new { r.TableId, r.TableName })
            .Select(g => new SalesReportTableLineDto
            {
                TableId = g.Key.TableId,
                TableName = g.Key.TableName,
                OrderCount = g.Count(),
                Revenue = g.Sum(r => r.Amount),
                Sessions = g.OrderBy(r => r.OpenedAt).ToList(),
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        var cancellations = facts.Cancellations.OrderByDescending(c => c.CancelledAt).ToList();

        var gifts = facts.Gifts
            .Select(g =>
            {
                var order = orderById[g.OrderId];
                var tableName = TableName(order.TableId);
                return new SalesReportGiftDto
                {
                    OrderId = g.OrderId,
                    OrderNumber = order.OrderNumber,
                    ReceiptNumber = order.ReceiptNumber,
                    TableName = string.IsNullOrEmpty(tableName) ? "—" : tableName,
                    MenuItemName = names.MenuItems[g.MenuItemId],
                    Quantity = g.Quantity,
                    Value = g.UnitPrice * g.Quantity,
                    GiftedAt = g.GiftedAtUtc,
                    GiftedBy = g.GiftedByUserId is int id && names.Users.TryGetValue(id, out var name) ? name : "—",
                };
            })
            .OrderByDescending(g => g.GiftedAt ?? DateTime.MinValue)
            .ToList();

        var productTotal = products.Sum(p => p.Revenue);
        foreach (var p in products)
            p.Percent = productTotal > 0 ? Math.Round(p.Revenue / productTotal * 100, 1) : 0;
        var categoryTotal = categories.Sum(c => c.Revenue);
        foreach (var c in categories)
            c.Percent = categoryTotal > 0 ? Math.Round(c.Revenue / categoryTotal * 100, 1) : 0;

        var returnedProducts = facts.ReturnedProducts
            .Select(r => new SalesReportReturnLineDto
            {
                MenuItemId = r.MenuItemId,
                Name = names.MenuItems[r.MenuItemId],
                Quantity = r.Quantity,
                Amount = r.Amount,
            })
            .OrderByDescending(x => x.Amount)
            .ToList();

        var totalRevenue = orders.Sum(o => o.TotalAmount);
        var totalReturns = facts.Returns.Sum(r => r.TotalAmount);

        var bankBreakdown = facts.BankRows
            .GroupBy(r => bankNameOf(r.BankId))
            .Select(g => new SalesReportBankDto { BankName = g.Key, PaymentCount = g.Count(), TotalAmount = g.Sum(r => r.Amount) })
            .OrderByDescending(x => x.TotalAmount)
            .ToList();

        var report = new SalesReportResponse
        {
            From = from,
            To = to,
            ReturnCount = facts.Returns.Count,
            TotalReturns = totalReturns,
            CashReturns = facts.Returns.Where(r => r.PaymentMethod == PaymentMethod.Cash).Sum(r => r.TotalAmount),
            CardReturns = facts.Returns.Where(r => r.PaymentMethod == PaymentMethod.Card).Sum(r => r.TotalAmount),
            CreditReturns = facts.Returns.Where(r => r.PaymentMethod == PaymentMethod.Credit).Sum(r => r.TotalAmount),
            NetRevenue = totalRevenue - totalReturns,
            ReturnedProducts = returnedProducts,
            TotalRevenue = totalRevenue,
            TotalDiscount = orders.Sum(o => o.DiscountAmount),
            CashTotal = orders.Where(o => o.PaymentMethod == PaymentMethod.Cash).Sum(o => o.TotalAmount),
            CardTotal = orders.Where(o => o.PaymentMethod == PaymentMethod.Card).Sum(o => o.TotalAmount),
            BankBreakdown = bankBreakdown,
            OrderCount = orders.Count,
            Products = products,
            Waiters = waiters,
            Categories = categories,
            Tables = tables,
            Receipts = receipts,
            TotalServiceCharge = orders.Sum(o => o.ServiceChargeAmount ?? 0),
            Cancellations = cancellations,
            Gifts = gifts,
        };

        await AddInsightsAsync(companyId, report, dayStart, restaurantId, previousFacts, now, cancellationToken);
        return report;
    }

    private async Task AddInsightsAsync(
        int companyId, SalesReportResponse report, TimeSpan dayStart, int? restaurantId, SalesFacts previousFacts, DateTime now,
        CancellationToken cancellationToken)
    {
        // ---- payment split: a bill paid in parts counts each part under its own method
        report.CashTotal = report.Receipts.Sum(r => r.CashAmount);
        report.CardTotal = report.Receipts.Sum(r => r.CardAmount);
        report.CreditTotal = report.Receipts.Sum(r => r.CreditAmount);

        var paidTotal = report.CashTotal + report.CardTotal + report.CreditTotal;
        report.PaymentMethods = new (PaymentMethod Method, decimal Amount)[]
            {
                (PaymentMethod.Cash, report.CashTotal),
                (PaymentMethod.Card, report.CardTotal),
                (PaymentMethod.Credit, report.CreditTotal),
            }
            .Where(p => p.Amount > 0)
            .OrderByDescending(p => p.Amount)
            .Select(p => new SalesReportPaymentShareDto
            {
                Method = p.Method.ToString(),
                Amount = p.Amount,
                Percent = SalesReportMath.Percent(p.Amount, paidTotal),
            })
            .ToList();

        // ---- earlier period
        var (previousFrom, previousTo) = SalesReportMath.PreviousWindow(report.From, report.To, now);
        var previous = previousFacts.Orders;

        report.Previous = new SalesReportPreviousDto
        {
            From = previousFrom,
            To = previousTo,
            TotalRevenue = previous.Sum(o => o.TotalAmount),
            CashTotal = previous.Sum(o => o.Cash),
            CardTotal = previous.Sum(o => o.Card),
            CreditTotal = previous.Sum(o => o.Credit),
            OrderCount = previous.Count,
        };
        report.RevenueChangePercent = SalesReportMath.Change(report.TotalRevenue, report.Previous.TotalRevenue);
        report.CashChangePercent = SalesReportMath.Change(report.CashTotal, report.Previous.CashTotal);
        report.CardChangePercent = SalesReportMath.Change(report.CardTotal, report.Previous.CardTotal);

        // ---- days
        var byDay = report.Receipts
            .Where(r => r.PaidAt != null)
            .ToLookup(r => SalesReportMath.BusinessDay(r.PaidAt!.Value, dayStart));
        report.Daily = SalesReportMath.Days(report.From, report.To, now, dayStart)
            .Select(day => new SalesReportDayDto
            {
                Date = day,
                Revenue = byDay[day].Sum(r => r.Amount),
                CashTotal = byDay[day].Sum(r => r.CashAmount),
                CardTotal = byDay[day].Sum(r => r.CardAmount),
                CreditTotal = byDay[day].Sum(r => r.CreditAmount),
                OrderCount = byDay[day].Count(),
            })
            .ToList();

        // ---- hours: the same split on the business clock, so one day still has a trend
        var byHour = report.Receipts
            .Where(r => r.PaidAt != null)
            .ToLookup(r => Application.Common.Helpers.BusinessTime.FromUtc(r.PaidAt!.Value).Hour);
        report.Hourly = Enumerable.Range(0, 24)
            .Select(hour => new SalesReportHourDto
            {
                Hour = hour,
                Revenue = byHour[hour].Sum(r => r.Amount),
                CashTotal = byHour[hour].Sum(r => r.CashAmount),
                CardTotal = byHour[hour].Sum(r => r.CardAmount),
                CreditTotal = byHour[hour].Sum(r => r.CreditAmount),
                OrderCount = byHour[hour].Count(),
            })
            .ToList();

        // ---- waiters: place, average, comparison and photo
        var waiterIds = report.Waiters.Select(w => w.WaiterId).ToList();
        var photos = (await _context.Employees.AsNoTracking()
                .Where(e => e.CompanyId == companyId && waiterIds.Contains(e.Id) && e.User != null)
                .Select(e => new { e.Id, e.User!.AvatarUrl })
                .ToListAsync(cancellationToken))
            .ToDictionary(e => e.Id, e => e.AvatarUrl);
        var before = previous.GroupBy(o => o.WaiterId).ToDictionary(g => g.Key, g => g.Sum(o => o.TotalAmount));
        var best = report.Waiters.Count == 0 ? 0 : report.Waiters.Max(w => w.Revenue);
        var rank = 0;
        foreach (var waiter in report.Waiters.OrderByDescending(w => w.Revenue).ThenByDescending(w => w.OrderCount))
        {
            waiter.Rank = ++rank;
            waiter.AverageCheck = waiter.OrderCount == 0 ? 0 : Math.Round(waiter.Revenue / waiter.OrderCount, 2, MidpointRounding.AwayFromZero);
            waiter.PercentOfBest = SalesReportMath.Percent(waiter.Revenue, best);
            waiter.PreviousRevenue = before.GetValueOrDefault(waiter.WaiterId);
            waiter.ChangePercent = SalesReportMath.Change(waiter.Revenue, waiter.PreviousRevenue);
            waiter.Status = SalesReportMath.WaiterStatus(waiter.Rank, waiter.Revenue, waiter.PreviousRevenue);
            waiter.PhotoUrl = photos.GetValueOrDefault(waiter.WaiterId);
        }

        // ---- floor tables: every active table, whether it earned anything or not
        var floor = await _context.RestaurantTables.AsNoTracking()
            .Where(t => t.CompanyId == companyId && t.IsActive && (restaurantId == null || t.RestaurantId == restaurantId)
                && (t.Type == RestaurantTableType.Masa || t.Type == RestaurantTableType.Kabinet))
            .Select(t => new SalesReportFloorTableDto
            {
                TableId = t.Id,
                TableName = t.Name,
                RestaurantId = t.RestaurantId,
                RestaurantName = t.Restaurant.Name,
                SectionId = t.SectionId,
                SectionName = t.Section != null ? t.Section.Name : null,
                Capacity = t.Capacity,
                PosX = t.PosX,
                PosY = t.PosY,
                Width = t.Width,
                Height = t.Height,
                Shape = t.Shape,
                Rotation = t.Rotation,
            })
            .ToListAsync(cancellationToken);
        var sittings = report.Receipts.ToLookup(r => r.TableId);
        foreach (var table in floor)
        {
            var own = sittings[table.TableId].ToList();
            var counted = own.Where(r => r.GuestCount > 0).ToList();
            table.OrderCount = own.Count;
            table.Revenue = own.Sum(r => r.Amount);
            table.GuestCount = counted.Sum(r => r.GuestCount!.Value);
            table.OccupancyPercent = table.Capacity > 0 && counted.Count > 0
                ? Math.Min(100, SalesReportMath.Percent((decimal)table.GuestCount / counted.Count, table.Capacity))
                : null;
        }
        var bestTable = floor.Count == 0 ? 0 : floor.Max(t => t.Revenue);
        foreach (var table in floor)
            table.Heat = SalesReportMath.Heat(table.Revenue, bestTable);
        report.FloorTables = floor
            .OrderBy(t => t.RestaurantId)
            .ThenBy(t => t.TableName, Application.RestaurantTables.NaturalNameComparer.Instance)
            .ToList();
    }

    private sealed record Names(
        Dictionary<int, string> MenuItems,
        Dictionary<int, (string Name, string? ImageUrl)> Categories,
        Dictionary<int, string> Waiters,
        Dictionary<int, string> Tables,
        Dictionary<int, string> Banks,
        Dictionary<int, string> Users);

    private async Task<Names> ReadNamesAsync(SalesFacts facts, CancellationToken cancellationToken)
    {
        var itemIds = facts.Products.Select(p => p.MenuItemId)
            .Concat(facts.ReturnedProducts.Select(r => r.MenuItemId))
            .Concat(facts.Gifts.Select(g => g.MenuItemId))
            .Distinct().ToList();
        var categoryIds = facts.Categories.Select(c => c.CategoryId).Distinct().ToList();
        var waiterIds = facts.Orders.Select(o => o.WaiterId).Distinct().ToList();
        var tableIds = facts.Orders.Select(o => o.TableId).Distinct().ToList();
        var bankIds = facts.BankRows.Select(b => b.BankId).Concat(facts.Orders.SelectMany(o => o.BankIds))
            .Where(id => id != null).Select(id => id!.Value).Distinct().ToList();
        var userIds = facts.Gifts.Where(g => g.GiftedByUserId != null).Select(g => g.GiftedByUserId!.Value).Distinct().ToList();

        var items = await _context.MenuItems.AsNoTracking().Where(m => itemIds.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name, cancellationToken);
        var categories = (await _context.MenuCategories.AsNoTracking().Where(c => categoryIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.ImageUrl }).ToListAsync(cancellationToken))
            .ToDictionary(c => c.Id, c => (c.Name, c.ImageUrl));
        var waiters = (await _context.Employees.AsNoTracking().Where(e => waiterIds.Contains(e.Id))
                .Select(e => new { e.Id, e.FirstName, e.LastName }).ToListAsync(cancellationToken))
            .ToDictionary(e => e.Id, e => (e.FirstName + " " + e.LastName).Trim());
        var tables = await _context.RestaurantTables.AsNoTracking().Where(t => tableIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);
        var banks = await _context.Counterparties.AsNoTracking().Where(c => bankIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var users = await _context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.UserName ?? "", cancellationToken);

        return new Names(items, categories, waiters, tables, banks, users);
    }
}
