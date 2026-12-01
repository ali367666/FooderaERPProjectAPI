using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Sales.Queries.GetStoreSale;

public record GetStoreSaleQuery(int Id) : IRequest<StoreSaleResponse>;
