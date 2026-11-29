namespace Application.BackOffice;

/// <param name="OpenOrdersAmount">What the unpaid, uncancelled orders on these tables add up to.</param>
public record TableCards(int Total, int Free, int Occupied, int TotalCapacity, decimal OpenOrdersAmount, decimal AverageHourlyRate);

/// <param name="Count">Cancelled ones are left out.</param>
/// <param name="Arrived">Seated or completed.</param>
public record ReservationCards(int Count, int ExpectedGuests, int Banquets, int Arrived);

/// <param name="UsedThisMonth">Orders opened this month that carry a discount and were not cancelled.</param>
public record DiscountCards(int Active, int Coupons, int HappyHours, int UsedThisMonth);

/// <param name="TodayCount">Orders opened in the current business day, cancelled ones left out.</param>
/// <param name="OpenCount">Not paid and not cancelled, whenever opened.</param>
public record OrderCards(int TodayCount, int OpenCount, int PaidToday, decimal TurnoverToday);

/// <param name="Waiting">Orders with lines the kitchen has not started.</param>
/// <param name="AveragePreparationMinutes">From start to ready, of today's lines; null when none has both times.</param>
/// <param name="CompletedToday">Orders whose kitchen lines became ready today and none is left to prepare.</param>
public record KitchenCards(int Waiting, int Preparing, int? AveragePreparationMinutes, int CompletedToday);

public record BranchCards(int Total, int Active, int MenuViews, int ActiveModules);

public record QrMenuCards(int ActiveMenus, int ViewsThisMonth, int TableCodes);

public interface IFloorCardsRepository
{
    Task<TableCards> TablesAsync(int companyId, int? restaurantId, Domain.Enums.RestaurantTableType? type, CancellationToken ct);
    Task<ReservationCards> ReservationsAsync(int companyId, int? restaurantId, DateTime date, CancellationToken ct);
    Task<DiscountCards> DiscountsAsync(int companyId, DateTime today, DateTime monthFromUtc, CancellationToken ct);
    Task<OrderCards> OrdersAsync(int companyId, int? restaurantId, DateTime todayFromUtc, CancellationToken ct);
    Task<KitchenCards> KitchenAsync(int companyId, int? restaurantId, DateTime todayFromUtc, CancellationToken ct);
    Task<BranchCards> BranchesAsync(int companyId, CancellationToken ct);
    Task<QrMenuCards> QrMenuAsync(int companyId, DateTime monthFromUtc, CancellationToken ct);

    /// <summary>Modules switched on and QR menu views of each branch.</summary>
    Task<Dictionary<int, (int Modules, int Views)>> BranchFiguresAsync(IReadOnlyCollection<int> restaurantIds, CancellationToken ct);
}
