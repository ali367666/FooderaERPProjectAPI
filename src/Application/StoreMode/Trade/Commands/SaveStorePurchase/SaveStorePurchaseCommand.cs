using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Commands.SaveStorePurchase;

public record SaveStorePurchaseCommand(int? Id, SaveStorePurchaseRequest Request) : IRequest<StorePurchaseResponse>;
