using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Returns.Queries.FindStoreSaleForReturn;

public record FindStoreSaleForReturnQuery(string DocumentNo) : IRequest<StoreSaleForReturnResponse>;
