namespace Application.Discounts.Dtos.Response;

/// <param name="UsedThisMonth">Orders opened this month that carry a discount and were not cancelled.</param>
public record DiscountCards(int Active, int Coupons, int HappyHours, int UsedThisMonth);
