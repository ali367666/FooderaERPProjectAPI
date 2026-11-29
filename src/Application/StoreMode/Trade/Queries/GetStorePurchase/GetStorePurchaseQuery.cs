using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStorePurchase;

public record GetStorePurchaseQuery(int Id) : IRequest<StorePurchaseResponse>;
