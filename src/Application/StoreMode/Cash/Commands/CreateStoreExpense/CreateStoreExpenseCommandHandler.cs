using Application.StoreMode.Cash.Dtos.Request;
using Application.StoreMode.Cash.Dtos.Response;
using Application.StoreMode.Cash.Queries.GetStoreShiftReport;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Cash.Commands.CreateStoreExpense;

public class CreateStoreExpenseCommandHandler : StoreExpensesHandlerBase, IRequestHandler<CreateStoreExpenseCommand, StoreExpenseResponse>
{
    private readonly IStoreExpenseRepository _expenses;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMediator _mediator;

    public CreateStoreExpenseCommandHandler(
        IStoreExpenseRepository expenses, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork, IMediator mediator)
    {
        _expenses = expenses;
        _store = store;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _mediator = mediator;
    }

    public async Task<StoreExpenseResponse> Handle(CreateStoreExpenseCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;
        var dto = command.Request;

        if (dto.Lines.Count == 0)
            throw new BadRequestException("Ən azı bir xərc sətri yazılmalıdır.");

        var itemsById = (await _expenses.GetItemsAsync(companyId, true, ct)).ToDictionary(i => i.Id);
        var shifts = new Dictionary<int, StoreCashShift>();
        var cashLeft = new Dictionary<int, decimal>();
        var prepared = new List<(CreateStoreExpenseLineRequest Line, decimal Amount, StoreCashShift Shift, StoreExpenseItem Item, StoreCashRegister Register)>();

        foreach (var (line, index) in dto.Lines.Select((l, i) => (l, i + 1)))
        {
            var amount = R2(line.Amount);
            if (amount <= 0)
                throw new BadRequestException($"{index}-ci sətirdə məbləğ 0-dan böyük olmalıdır.");
            if (!itemsById.TryGetValue(line.ExpenseItemId, out var item) || !item.IsActive)
                throw new BadRequestException($"{index}-ci sətirdə xərc maddəsi seçilməyib.");
            var register = await _store.GetRegisterAsync(line.RegisterId, companyId, ct)
                ?? throw new BadRequestException($"{index}-ci sətirdə kassa seçilməyib.");

            if (!shifts.TryGetValue(register.Id, out var shift))
            {
                shift = await _store.GetOpenShiftForRegisterAsync(register.Id, ct)
                    ?? throw new BadRequestException($"“{register.Name}” kassasında açıq növbə yoxdur: xərc növbənin kassasından çıxır. Əvvəlcə növbəni açın.");
                shifts[register.Id] = shift;
                cashLeft[register.Id] = (await _mediator.Send(new GetStoreShiftReportQuery(shift.Id), ct)).ExpectedCash;
            }

            // The money has to be in the till; several lines of the same till add up.
            if (amount > cashLeft[register.Id])
                throw new BadRequestException($"“{register.Name}” kassasında bu qədər nağd yoxdur (var: {cashLeft[register.Id]:0.00}).");
            cashLeft[register.Id] -= amount;

            prepared.Add((line, amount, shift, item, register));
        }

        var expense = new StoreExpense
        {
            CompanyId = companyId,
            DocumentNo = Guid.NewGuid().ToString("N"),
            DocumentDate = DateTime.UtcNow,
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim(),
            CreatedByUserId = userId,
        };

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            await _expenses.AddExpenseAsync(expense, ct);
            await _expenses.SaveChangesAsync(ct);
            expense.DocumentNo = $"XR-{expense.Id:D7}";

            var movements = new List<(StoreExpenseLine Line, StoreCashMovement Movement)>();
            foreach (var (line, amount, shift, item, register) in prepared)
            {
                var payee = string.IsNullOrWhiteSpace(line.Payee) ? null : line.Payee.Trim();
                var expenseLine = new StoreExpenseLine
                {
                    StoreExpenseId = expense.Id,
                    StoreCashRegisterId = register.Id,
                    StoreCashShiftId = shift.Id,
                    StoreExpenseItemId = item.Id,
                    Payee = payee,
                    Amount = amount,
                    Note = string.IsNullOrWhiteSpace(line.Note) ? null : line.Note.Trim(),
                    CreatedByUserId = userId,
                };
                expense.Lines.Add(expenseLine);

                var movement = new StoreCashMovement
                {
                    CompanyId = companyId,
                    StoreCashShiftId = shift.Id,
                    Type = StoreCashMovementType.Out,
                    Amount = amount,
                    Reason = $"Xərc {expense.DocumentNo}: {item.Name}" + (payee is null ? string.Empty : $" — {payee}"),
                    CreatedByUserId = userId,
                };
                await _store.AddCashMovementAsync(movement, ct);
                movements.Add((expenseLine, movement));
            }

            await _expenses.SaveChangesAsync(ct);
            foreach (var (line, movement) in movements)
                line.StoreCashMovementId = movement.Id;
            await _expenses.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        var created = await _expenses.GetExpenseAsync(expense.Id, companyId, ct) ?? expense;
        return await MapExpenseAsync(created, await _store.GetUserNamesAsync(new[] { userId }, ct));
    }
}
