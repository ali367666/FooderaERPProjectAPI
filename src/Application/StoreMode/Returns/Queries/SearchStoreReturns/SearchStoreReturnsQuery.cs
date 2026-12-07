using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Returns.Queries.SearchStoreReturns;

public record SearchStoreReturnsQuery(DateTime? From, DateTime? To, int? RestaurantId = null) : IRequest<List<StoreReturnResponse>>;
