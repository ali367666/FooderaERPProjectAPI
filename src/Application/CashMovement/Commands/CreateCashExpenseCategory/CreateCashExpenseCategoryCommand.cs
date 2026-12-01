using Application.CashMovement.Dtos.Request;
using Application.CashMovement.Dtos.Response;
using MediatR;

namespace Application.CashMovement.Commands.CreateCashExpenseCategory;

public record CreateCashExpenseCategoryCommand(SaveCashExpenseCategoryRequest Request) : IRequest<CashExpenseCategoryResponse>;
