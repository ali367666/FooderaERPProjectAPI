using Application.StoreMode.Cash.Dtos;
using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;

namespace Application.StoreMode.Cash;

/// <summary>What the handlers split from this feature share.</summary>
public abstract class StoreCashHandlerBase
{
    protected readonly IStoreRepository _repository;
    protected readonly IStoreCustomerRepository _customers;
    protected readonly ICurrentUserService _currentUser;

    protected StoreCashHandlerBase(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser)
    {
        _repository = repository;
        _customers = customers;
        _currentUser = currentUser;
    }

    /// <summary>The X-Report of an open shift or the Z-Report of a closed one, worked out from its sales and cash movements.</summary>
    protected async Task<StoreShiftReportResponse> BuildReportAsync(int shiftId, CancellationToken ct)
    {
        var shift = await _repository.GetShiftAsync(shiftId, _currentUser.CompanyId, ct)
            ?? throw new NotFoundException("Növbə tapılmadı.");

        var sales = await _repository.GetSalesForShiftAsync(shift.Id, ct);
        var movements = await _repository.GetCashMovementsAsync(shift.Id, ct);
        var returns = await _repository.GetReturnsForShiftAsync(shift.Id, ct);
        var customerPayments = await _customers.GetPaymentsForShiftAsync(shift.Id, ct);

        var completed = sales.Where(s => s.Status == StoreSaleStatus.Completed).ToList();
        var cancelled = sales.Where(s => s.Status == StoreSaleStatus.Cancelled).ToList();

        var payments = completed.SelectMany(s => s.Payments)
            .GroupBy(p => p.Method)
            .Select(g => new StorePaymentTotalResponse { Method = g.Key, Amount = g.Sum(p => p.Amount) })
            .ToList();
        // What stayed in the till as cash is what was handed over minus the change.
        var cashFromSales = StoreShiftMapper.CashFromSales(completed);
        var cashRow = payments.FirstOrDefault(p => p.Method == StorePaymentMethod.Cash);
        if (cashRow is not null)
            cashRow.Amount = cashFromSales;

        var cashIn = movements.Where(m => m.Type == StoreCashMovementType.In).Sum(m => m.Amount);
        var cashOut = movements.Where(m => m.Type == StoreCashMovementType.Out).Sum(m => m.Amount);
        var cashRefunds = returns.Where(r => r.RefundMethod == StorePaymentMethod.Cash).Sum(r => r.RefundAmount);
        var cardRefunds = returns.Where(r => r.RefundMethod == StorePaymentMethod.Card).Sum(r => r.RefundAmount);
        var customerCash = customerPayments.Where(p => p.Method == StorePaymentMethod.Cash).Sum(p => p.Amount);
        var customerCard = customerPayments.Where(p => p.Method == StorePaymentMethod.Card).Sum(p => p.Amount);

        var userIds = new List<int> { shift.CashierUserId };
        userIds.AddRange(movements.Select(m => m.CreatedByUserId).OfType<int>());
        var names = await _repository.GetUserNamesAsync(userIds, ct);

        return new StoreShiftReportResponse
        {
            Shift = StoreShiftMapper.ToResponse(shift, names),
            IsFinal = shift.Status == StoreShiftStatus.Closed,
            SalesCount = completed.Count,
            GrossSales = completed.Sum(s => s.SubTotal),
            Discounts = completed.Sum(s => s.DiscountTotal),
            NetSales = completed.Sum(s => s.Total),
            Vat = completed.Sum(s => s.VatTotal),
            CancelledCount = cancelled.Count,
            CancelledTotal = cancelled.Sum(s => s.Total),
            Payments = payments.OrderBy(p => p.Method).ToList(),
            CashIn = cashIn,
            CashOut = cashOut,
            CashMovements = movements.Select(m => new StoreCashMovementResponse
            {
                Id = m.Id,
                CreatedAtUtc = m.CreatedAtUtc,
                Type = m.Type,
                Amount = m.Amount,
                Reason = m.Reason,
                CreatedByUserName = m.CreatedByUserId is { } id && names.TryGetValue(id, out var n) ? n : null,
            }).ToList(),
            CustomerPaymentsCash = customerCash,
            CustomerPaymentsCard = customerCard,
            ReturnsCount = returns.Count,
            ReturnsTotal = returns.Sum(r => r.TotalAmount),
            CashRefunds = cashRefunds,
            CardRefunds = cardRefunds,
            ExpectedCash = shift.OpeningCash + cashFromSales + customerCash + cashIn - cashOut - cashRefunds,
        };
    }
}
