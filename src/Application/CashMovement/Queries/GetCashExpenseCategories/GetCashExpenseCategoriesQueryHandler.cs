using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.CashMovement.Dtos.Response;
using AutoMapper;
using MediatR;

namespace Application.CashMovement.Queries.GetCashExpenseCategories;

public class GetCashExpenseCategoriesQueryHandler : IRequestHandler<GetCashExpenseCategoriesQuery, List<CashExpenseCategoryResponse>>
{
    private readonly ICashExpenseCategoryRepository _categories;
    private readonly IMapper _mapper;
    private readonly ICurrentUserService _currentUser;

    public GetCashExpenseCategoriesQueryHandler(
        ICashExpenseCategoryRepository categories, IMapper mapper, ICurrentUserService currentUser)
    {
        _categories = categories;
        _mapper = mapper;
        _currentUser = currentUser;
    }

    public async Task<List<CashExpenseCategoryResponse>> Handle(GetCashExpenseCategoriesQuery query, CancellationToken ct)
        => _mapper.Map<List<CashExpenseCategoryResponse>>(await _categories.GetAllAsync(_currentUser.CompanyId, ct));
}
