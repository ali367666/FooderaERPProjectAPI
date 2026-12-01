using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStoreSuppliers;

public record GetStoreSuppliersQuery(bool IncludeInactive) : IRequest<List<StoreSupplierResponse>>;
