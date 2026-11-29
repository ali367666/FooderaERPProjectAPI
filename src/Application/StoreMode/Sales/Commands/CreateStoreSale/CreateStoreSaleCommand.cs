using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Sales.Commands.CreateStoreSale;

public record CreateStoreSaleCommand(CreateStoreSaleRequest Request) : IRequest<StoreSaleResponse>;
