using Application.Analytics.Dtos;
using MediatR;

namespace Application.Analytics.Queries;

public class GetDashboardAnalyticsQuery : IRequest<DashboardAnalyticsResponse>
{
    /// <summary>One branch only; empty = the whole company.</summary>
    public int? RestaurantId { get; init; }
}
