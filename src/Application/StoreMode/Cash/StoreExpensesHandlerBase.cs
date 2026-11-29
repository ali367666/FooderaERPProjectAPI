using Application.StoreMode.Cash.Dtos.Response;
using Domain.Entities.StoreMode;

namespace Application.StoreMode.Cash;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreExpensesHandlerBase
{
    protected static decimal R2(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    protected static StoreExpenseItemResponse Map(StoreExpenseItem i) => new() { Id = i.Id, Name = i.Name, IsActive = i.IsActive };

    protected async Task<StoreExpenseResponse> MapExpenseAsync(StoreExpense e, IReadOnlyDictionary<int, string> names)
    {
        await Task.CompletedTask;
        return new StoreExpenseResponse
        {
            Id = e.Id,
            DocumentNo = e.DocumentNo,
            DocumentDate = e.DocumentDate,
            Note = e.Note,
            AuthorName = e.CreatedByUserId is { } u && names.TryGetValue(u, out var n) ? n : null,
            Total = R2(e.Lines.Sum(l => l.Amount)),
            IsCancelled = e.CancelledAtUtc != null,
            CancelledAtUtc = e.CancelledAtUtc,
            CancelReason = e.CancelReason,
            Lines = e.Lines.OrderBy(l => l.Id).Select(l => new StoreExpenseLineResponse
            {
                Id = l.Id,
                RegisterId = l.StoreCashRegisterId,
                RegisterName = l.StoreCashRegister?.Name ?? string.Empty,
                ExpenseItemId = l.StoreExpenseItemId,
                ExpenseItemName = l.StoreExpenseItem?.Name ?? string.Empty,
                Payee = l.Payee,
                Amount = l.Amount,
                Note = l.Note,
            }).ToList(),
        };
    }
}
