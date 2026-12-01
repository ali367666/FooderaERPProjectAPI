using Application.RestaurantTables.Dtos.Response;
using MediatR;
using Domain.Enums;

namespace Application.RestaurantTables.Queries.GetTableCards;

public record GetTableCardsQuery(int? RestaurantId, RestaurantTableType? Type) : IRequest<TableCards>;
