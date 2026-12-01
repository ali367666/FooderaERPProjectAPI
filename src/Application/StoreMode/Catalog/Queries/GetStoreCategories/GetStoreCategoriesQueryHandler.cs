using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Catalog.Queries.GetStoreCategories;

public class GetStoreCategoriesQueryHandler : StoreCategoryHandlerBase, IRequestHandler<GetStoreCategoriesQuery, List<StoreCategoryResponse>>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;

    public GetStoreCategoriesQueryHandler(IStoreRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
    }

    public async Task<List<StoreCategoryResponse>> Handle(GetStoreCategoriesQuery query, CancellationToken ct)
    {
        var rows = await _repository.GetCategoriesAsync(_currentUser.CompanyId, ct);
        return rows.Select(Map).ToList();
    }
}
