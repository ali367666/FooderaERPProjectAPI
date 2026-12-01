using Application.StoreMode.Cash.Dtos.Request;
using Application.StoreMode.Cash.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Commands.SaveStoreExpenseItem;

public record SaveStoreExpenseItemCommand(int? Id, SaveStoreExpenseItemRequest Request) : IRequest<StoreExpenseItemResponse>;
