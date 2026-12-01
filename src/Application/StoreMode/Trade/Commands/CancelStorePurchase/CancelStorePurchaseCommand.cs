using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Commands.CancelStorePurchase;

public record CancelStorePurchaseCommand(int Id, CancelStorePurchaseRequest Request) : IRequest<StorePurchaseResponse>;
