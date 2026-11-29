using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Returns.Queries.GetStoreReturn;

public record GetStoreReturnQuery(int Id) : IRequest<StoreReturnResponse>;
