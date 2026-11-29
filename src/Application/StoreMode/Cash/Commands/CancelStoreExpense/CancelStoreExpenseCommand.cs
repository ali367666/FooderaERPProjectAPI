using Application.StoreMode.Cash.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.CancelStoreExpense;

public record CancelStoreExpenseCommand(int Id, string Reason) : IRequest<StoreExpenseResponse>;
