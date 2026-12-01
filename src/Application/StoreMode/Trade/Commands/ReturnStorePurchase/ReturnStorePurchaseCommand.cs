using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ReturnStorePurchase;

public record ReturnStorePurchaseCommand(int Id, ReturnStorePurchaseRequest Request) : IRequest<StorePurchaseResponse>;
