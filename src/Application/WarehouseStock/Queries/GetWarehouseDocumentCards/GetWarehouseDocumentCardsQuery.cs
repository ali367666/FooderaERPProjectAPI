using Application.WarehouseStock.Dtos.Response;
using MediatR;

namespace Application.WarehouseStock.Queries.GetWarehouseDocumentCards;

public record GetWarehouseDocumentCardsQuery() : IRequest<WarehouseDocumentCards>;
