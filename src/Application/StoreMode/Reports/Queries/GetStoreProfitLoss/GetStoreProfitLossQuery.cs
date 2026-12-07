using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProfitLoss;

/// <summary>
/// The result of a period (dövrün nəticəsi): what was sold, what the goods cost, the gross profit, the other expenses paid out of the tills and the
/// net income. The cost of goods follows the company's costing method (average, FIFO or LIFO) because it is the cost stored on each sale.
/// </summary>
public record GetStoreProfitLossQuery(DateTime From, DateTime To, int? RestaurantId = null) : IRequest<StoreProfitLossResponse>;
