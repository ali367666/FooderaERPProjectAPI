using Application.StoreMode.Cash.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreExpenses;

public record GetStoreExpensesQuery(
    DateTime? From, DateTime? To, int? RegisterId, int? ExpenseItemId, string? Payee, string? Code, bool IncludeCancelled)
    : IRequest<StoreExpenseListResponse>;
