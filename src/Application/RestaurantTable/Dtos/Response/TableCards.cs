namespace Application.RestaurantTables.Dtos.Response;

/// <param name="OpenOrdersAmount">What the unpaid, uncancelled orders on these tables add up to.</param>
public record TableCards(int Total, int Free, int Occupied, int TotalCapacity, decimal OpenOrdersAmount, decimal AverageHourlyRate);
