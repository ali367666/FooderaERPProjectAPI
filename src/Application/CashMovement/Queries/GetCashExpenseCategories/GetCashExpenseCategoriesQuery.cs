using Application.CashMovement.Dtos.Response;
using MediatR;

namespace Application.CashMovement.Queries.GetCashExpenseCategories;

public record GetCashExpenseCategoriesQuery : IRequest<List<CashExpenseCategoryResponse>>;
