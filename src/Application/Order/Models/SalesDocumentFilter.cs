namespace Application.Order.Models;

public record SalesDocumentFilter(
    int CompanyId, DateTime? FromUtc, DateTime? ToUtcExclusive, string? Status, string? Search, int? RestaurantId);
