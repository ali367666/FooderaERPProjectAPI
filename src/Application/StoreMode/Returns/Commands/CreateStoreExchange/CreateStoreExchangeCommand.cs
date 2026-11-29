using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Returns.Commands.CreateStoreExchange;

public record CreateStoreExchangeCommand(CreateStoreExchangeRequest Request) : IRequest<StoreExchangeResponse>;
