using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Cash.Queries.GetStoreShifts;

/// <summary>
/// The shifts, narrowed by till, cashier and date / time range. <paramref name="Code"/> (NV-000123, or just 123) finds one shift document
/// whatever its date.
/// </summary>
public record GetStoreShiftsQuery(int? RegisterId, DateTime? From, DateTime? To, int? CashierUserId = null, string? Code = null)
    : IRequest<List<StoreShiftResponse>>;
