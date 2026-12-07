using Application.Analytics.Dtos;
using MediatR;

namespace Application.Analytics.Queries;

public class GetFoodCostQuery : IRequest<List<FoodCostResponse>>
{
    /// <summary>One branch only; empty = the whole company.</summary>
    public int? RestaurantId { get; init; }
}
