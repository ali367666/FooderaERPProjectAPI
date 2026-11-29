using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Commands.ConfirmStorePurchase;

public record ConfirmStorePurchaseCommand(int Id, ConfirmStorePurchaseRequest Request) : IRequest<StorePurchaseResponse>;
