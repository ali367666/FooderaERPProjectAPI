using Application.StoreMode.Dtos.Response;
using Domain.Entities.StoreMode;
using Domain.Enums;

namespace Application.StoreMode.Cash.Dtos;

internal static class StoreShiftMapper
{
    public static StoreShiftResponse ToResponse(StoreCashShift s, IReadOnlyDictionary<int, string> names) => new()
    {
        Id = s.Id,
        StoreCashRegisterId = s.StoreCashRegisterId,
        RegisterName = s.StoreCashRegister?.Name ?? string.Empty,
        RestaurantId = s.RestaurantId,
        CashierUserId = s.CashierUserId,
        CashierName = names.TryGetValue(s.CashierUserId, out var n) ? n : null,
        Status = s.Status,
        OpenedAtUtc = s.OpenedAtUtc,
        OpeningCash = s.OpeningCash,
        ClosedAtUtc = s.ClosedAtUtc,
        ExpectedCash = s.ExpectedCash,
        ActualCash = s.ActualCash,
        CashDifference = s.CashDifference,
    };

    /// <summary>Cash that stayed in the till from sales: cash handed over minus the change given back.</summary>
    public static decimal CashFromSales(IEnumerable<StoreSale> completedSales) =>
        completedSales.Sum(s => s.Payments.Where(p => p.Method == StorePaymentMethod.Cash).Sum(p => p.Amount) - s.ChangeAmount);
}
