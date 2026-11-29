using Application.StoreMode.Cash.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Cash.Commands.CancelStoreExpense;

public class CancelStoreExpenseCommandHandler : StoreExpensesHandlerBase, IRequestHandler<CancelStoreExpenseCommand, StoreExpenseResponse>
{
    private readonly IStoreExpenseRepository _expenses;
    private readonly IStoreRepository _store;
    private readonly ICurrentUserService _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public CancelStoreExpenseCommandHandler(
        IStoreExpenseRepository expenses, IStoreRepository store, ICurrentUserService currentUser, IUnitOfWork unitOfWork)
    {
        _expenses = expenses;
        _store = store;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<StoreExpenseResponse> Handle(CancelStoreExpenseCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var userId = _currentUser.UserId;

        var expense = await _expenses.GetExpenseAsync(command.Id, companyId, ct) ?? throw new NotFoundException("Xərc sənədi tapılmadı.");
        if (expense.CancelledAtUtc != null)
            throw new BadRequestException("Bu sənəd artıq ləğv edilib.");
        if (string.IsNullOrWhiteSpace(command.Reason))
            throw new BadRequestException("Ləğvin səbəbi yazılmalıdır.");

        // The money goes back into each till's open shift.
        var shifts = new Dictionary<int, StoreCashShift>();
        foreach (var registerId in expense.Lines.Select(l => l.StoreCashRegisterId).Distinct())
        {
            var register = expense.Lines.First(l => l.StoreCashRegisterId == registerId).StoreCashRegister;
            shifts[registerId] = await _store.GetOpenShiftForRegisterAsync(registerId, ct)
                ?? throw new BadRequestException($"Ləğv üçün “{register?.Name}” kassasında açıq növbə olmalıdır: pul növbənin kassasına qayıdır.");
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var reversals = new List<(StoreExpenseLine Line, StoreCashMovement Movement)>();
            foreach (var line in expense.Lines)
            {
                var movement = new StoreCashMovement
                {
                    CompanyId = companyId,
                    StoreCashShiftId = shifts[line.StoreCashRegisterId].Id,
                    Type = StoreCashMovementType.In,
                    Amount = line.Amount,
                    Reason = $"Xərc ləğvi {expense.DocumentNo}: {command.Reason.Trim()}",
                    CreatedByUserId = userId,
                };
                await _store.AddCashMovementAsync(movement, ct);
                reversals.Add((line, movement));
            }

            expense.CancelledAtUtc = DateTime.UtcNow;
            expense.CancelledByUserId = userId;
            expense.CancelReason = command.Reason.Trim();
            await _expenses.SaveChangesAsync(ct);

            foreach (var (line, movement) in reversals)
                line.ReversalMovementId = movement.Id;
            await _expenses.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }

        return await MapExpenseAsync(expense, await _store.GetUserNamesAsync(expense.CreatedByUserId is { } u ? new[] { u } : Array.Empty<int>(), ct));
    }
}
