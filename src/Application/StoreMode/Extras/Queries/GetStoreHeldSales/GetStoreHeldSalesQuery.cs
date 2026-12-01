using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Extras.Queries.GetStoreHeldSales;

// ---- Held sales ----------------------------------------------------------------------------

public record GetStoreHeldSalesQuery(int RegisterId) : IRequest<List<StoreHeldSaleResponse>>;
