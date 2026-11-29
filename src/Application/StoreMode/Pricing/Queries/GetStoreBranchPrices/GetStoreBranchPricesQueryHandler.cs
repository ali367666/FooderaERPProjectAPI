using Application.StoreMode.Pricing.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Pricing.Queries.GetStoreBranchPrices;

public class GetStoreBranchPricesQueryHandler : IRequestHandler<GetStoreBranchPricesQuery, List<StoreBranchPriceItem>>
{
    private readonly IStorePricingRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStoreBranchPricesQueryHandler(IStorePricingRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<List<StoreBranchPriceItem>> Handle(GetStoreBranchPricesQuery query, CancellationToken ct)
        => (await _repository.GetProductBranchPricesAsync(_currentUser.CompanyId, query.ProductId, ct))
            .Select(x => new StoreBranchPriceItem { BranchId = x.BranchId, SalePrice = x.SalePrice }).ToList();
}
