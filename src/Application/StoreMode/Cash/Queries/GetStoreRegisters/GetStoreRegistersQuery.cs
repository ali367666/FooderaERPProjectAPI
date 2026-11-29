using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreRegisters;

public record GetStoreRegistersQuery(int? RestaurantId) : IRequest<List<StoreCashRegisterResponse>>;
