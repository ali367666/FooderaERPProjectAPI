using Application.StoreMode.Dtos.Request;
using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Returns.Commands.CreateStoreReturn;

public record CreateStoreReturnCommand(CreateStoreReturnRequest Request) : IRequest<StoreReturnResponse>;
