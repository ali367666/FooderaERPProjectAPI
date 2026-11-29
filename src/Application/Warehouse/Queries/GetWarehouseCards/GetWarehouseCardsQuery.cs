using Application.Warehouse.Dtos.Response;
using MediatR;

namespace Application.Warehouse.Queries.GetWarehouseCards;

public record GetWarehouseCardsQuery() : IRequest<WarehouseCards>;
