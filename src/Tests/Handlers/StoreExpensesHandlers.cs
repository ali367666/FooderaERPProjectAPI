using MediatR;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Cash.Commands.CancelStoreExpense;
using Application.StoreMode.Cash.Commands.CreateStoreExpense;
using Application.StoreMode.Cash.Commands.SaveStoreExpenseItem;
using Application.StoreMode.Cash.Dtos.Response;
using Application.StoreMode.Cash.Queries.GetStoreExpenseItems;
using Application.StoreMode.Cash.Queries.GetStoreExpenses;

namespace Tests;

/// <summary>Sends each request to its own handler, so one object can drive the whole feature in a test.</summary>
public class StoreExpensesHandlers
{
    private readonly GetStoreExpenseItemsQueryHandler _getStoreExpenseItemsQuery;
    private readonly SaveStoreExpenseItemCommandHandler _saveStoreExpenseItemCommand;
    private readonly GetStoreExpensesQueryHandler _getStoreExpensesQuery;
    private readonly CreateStoreExpenseCommandHandler _createStoreExpenseCommand;
    private readonly CancelStoreExpenseCommandHandler _cancelStoreExpenseCommand;

    public StoreExpensesHandlers(
        IStoreExpenseRepository expenses, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, IMediator mediator)
    {
        _getStoreExpenseItemsQuery = new GetStoreExpenseItemsQueryHandler(expenses, currentUser);
        _saveStoreExpenseItemCommand = new SaveStoreExpenseItemCommandHandler(expenses, currentUser);
        _getStoreExpensesQuery = new GetStoreExpensesQueryHandler(expenses, store, currentUser);
        _createStoreExpenseCommand = new CreateStoreExpenseCommandHandler(expenses, store, currentUser, unitOfWork, mediator);
        _cancelStoreExpenseCommand = new CancelStoreExpenseCommandHandler(expenses, store, currentUser, unitOfWork);
    }

    public Task<List<StoreExpenseItemResponse>> Handle(GetStoreExpenseItemsQuery request, CancellationToken ct = default)
        => _getStoreExpenseItemsQuery.Handle(request, ct);

    public Task<StoreExpenseItemResponse> Handle(SaveStoreExpenseItemCommand request, CancellationToken ct = default)
        => _saveStoreExpenseItemCommand.Handle(request, ct);

    public Task<StoreExpenseListResponse> Handle(GetStoreExpensesQuery request, CancellationToken ct = default)
        => _getStoreExpensesQuery.Handle(request, ct);

    public Task<StoreExpenseResponse> Handle(CreateStoreExpenseCommand request, CancellationToken ct = default)
        => _createStoreExpenseCommand.Handle(request, ct);

    public Task<StoreExpenseResponse> Handle(CancelStoreExpenseCommand request, CancellationToken ct = default)
        => _cancelStoreExpenseCommand.Handle(request, ct);
}
