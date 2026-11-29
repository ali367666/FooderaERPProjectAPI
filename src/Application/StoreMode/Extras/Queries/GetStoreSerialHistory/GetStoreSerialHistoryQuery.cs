using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Extras.Queries.GetStoreSerialHistory;

public record GetStoreSerialHistoryQuery(int Id) : IRequest<StoreSerialUnitResponse>;
