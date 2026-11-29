using Application.StoreMode.Cash.Dtos.Request;
using Application.StoreMode.Cash.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.CreateStoreExpense;

public record CreateStoreExpenseCommand(CreateStoreExpenseRequest Request) : IRequest<StoreExpenseResponse>;
