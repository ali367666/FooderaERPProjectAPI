using Domain.Enums;

namespace Application.StoreMode.Reports.Models;

public record BonusRow(int CustomerId, string CustomerName, StoreBonusEntryType Type, decimal Amount);
