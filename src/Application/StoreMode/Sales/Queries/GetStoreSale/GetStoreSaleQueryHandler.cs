using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Sales.Queries.GetStoreSale;

public class GetStoreSaleQueryHandler : IRequestHandler<GetStoreSaleQuery, StoreSaleResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly StoreSaleProcessor _processor;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreSaleQueryHandler(
        Application.StoreMode.Access.StoreAccessService access, IStoreRepository repository, ICurrentUserService currentUser, StoreSaleProcessor processor)
    {
        _repository = repository;
        _currentUser = currentUser;
        _processor = processor;
        _access = access;
    }

    public async Task<StoreSaleResponse> Handle(GetStoreSaleQuery query, CancellationToken ct)
    {
        var sale = await _repository.GetSaleAsync(query.Id, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Satış tapılmadı.");
        await _access.EnsureBranchAsync(sale.RestaurantId, ct);
        return await _processor.MapAsync(sale, ct);
    }
}
