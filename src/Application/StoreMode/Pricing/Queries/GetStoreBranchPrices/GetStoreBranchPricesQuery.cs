using Application.StoreMode.Pricing.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Pricing.Queries.GetStoreBranchPrices;

public record GetStoreBranchPricesQuery(int ProductId) : IRequest<List<StoreBranchPriceItem>>;
