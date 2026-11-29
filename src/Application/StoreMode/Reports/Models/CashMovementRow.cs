using Domain.Enums;

namespace Application.StoreMode.Reports.Models;

public record CashMovementRow(int Id, DateTime CreatedAtUtc, int ShiftId, string RegisterName, StoreCashMovementType Type, decimal Amount, string Reason, int? UserId);
