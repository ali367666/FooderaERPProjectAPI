using Application.Order.Dtos.Request;
using Application.Order.Dtos.Response;
using MediatR;

namespace Application.Order.Queries.GetSalesDocuments;

public record GetSalesDocumentsQuery(SalesDocumentsRequest Request) : IRequest<SalesDocumentsResponse>;
