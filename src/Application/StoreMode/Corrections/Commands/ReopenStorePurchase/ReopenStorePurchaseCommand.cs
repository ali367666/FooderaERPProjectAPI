using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Corrections.Commands.ReopenStorePurchase;

public record ReopenStorePurchaseCommand(int Id, ReopenStorePurchaseRequest Request) : IRequest<StorePurchaseResponse>;
