namespace Application.Orders.Dtos.Response;

/// <param name="TodayCount">Orders opened in the current business day, cancelled ones left out.</param>
/// <param name="OpenCount">Not paid and not cancelled, whenever opened.</param>
public record OrderCards(int TodayCount, int OpenCount, int PaidToday, decimal TurnoverToday);
