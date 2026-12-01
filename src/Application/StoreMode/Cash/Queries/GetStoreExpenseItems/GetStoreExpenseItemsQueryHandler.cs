using Application.StoreMode.Cash.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreExpenseItems;

public class GetStoreExpenseItemsQueryHandler : StoreExpensesHandlerBase, IRequestHandler<GetStoreExpenseItemsQuery, List<StoreExpenseItemResponse>>
{
    private readonly IStoreExpenseRepository _expenses;
    private readonly ICurrentUserService _currentUser;

    public GetStoreExpenseItemsQueryHandler(IStoreExpenseRepository expenses, ICurrentUserService currentUser)
    {
        _expenses = expenses;
        _currentUser = currentUser;
    }

    public async Task<List<StoreExpenseItemResponse>> Handle(GetStoreExpenseItemsQuery query, CancellationToken ct)
        => (await _expenses.GetItemsAsync(_currentUser.CompanyId, query.IncludeInactive, ct)).Select(Map).ToList();
}
