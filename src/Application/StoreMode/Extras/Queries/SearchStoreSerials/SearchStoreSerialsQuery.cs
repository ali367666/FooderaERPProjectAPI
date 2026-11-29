using Application.StoreMode.Dtos.Response;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Extras.Queries.SearchStoreSerials;

// ---- Serial / IMEI -------------------------------------------------------------------------

public record SearchStoreSerialsQuery(string? Term, int? ProductId, int? WarehouseId, StoreSerialStatus? Status)
    : IRequest<List<StoreSerialUnitResponse>>;
