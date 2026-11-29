using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Extras.Commands.HoldStoreSale;

public record HoldStoreSaleCommand(HoldStoreSaleRequest Request) : IRequest<StoreHeldSaleResponse>;
