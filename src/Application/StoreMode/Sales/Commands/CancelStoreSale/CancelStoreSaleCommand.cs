using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Sales.Commands.CancelStoreSale;

public record CancelStoreSaleCommand(int Id, CancelStoreSaleRequest Request) : IRequest<StoreSaleResponse>;
