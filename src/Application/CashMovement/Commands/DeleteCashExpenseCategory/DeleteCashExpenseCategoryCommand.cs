using MediatR;

namespace Application.CashMovement.Commands.DeleteCashExpenseCategory;

public record DeleteCashExpenseCategoryCommand(int Id) : IRequest;
