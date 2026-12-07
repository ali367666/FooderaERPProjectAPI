using Application.Analytics.Dtos;

namespace Application.Common.Interfaces.Abstracts.Repositories;

public interface IAnalyticsRepository
{
    Task<DashboardAnalyticsResponse> GetDashboardAsync(int companyId, CancellationToken cancellationToken, int? restaurantId = null);
    Task<List<FoodCostResponse>> GetFoodCostAsync(int companyId, CancellationToken cancellationToken, int? restaurantId = null);
    Task<SalesReportResponse> GetSalesReportAsync(int companyId, DateTime from, DateTime to, int? restaurantId, CancellationToken cancellationToken);
    /// <summary>The paid receipts of a period narrowed by table, waiter, payment, bank, amount, time of day and text, one page at a time.</summary>
    Task<SalesReceiptsResponse> SearchReceiptsAsync(int companyId, SalesReceiptFilter filter, CancellationToken cancellationToken);
    /// <summary>Fills what the report page compares and draws: payment split, earlier period, days, waiters and the floor tables.</summary>
    Task AddSalesInsightsAsync(int companyId, SalesReportResponse report, TimeSpan dayStart, int? restaurantId, CancellationToken cancellationToken);
}
