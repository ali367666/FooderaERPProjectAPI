using Domain.Enums;

namespace Application.StoreMode.Reports.Models;

public record CreditSaleRow(int CustomerId, string CustomerName, StoreLedgerEntryType Type, decimal Amount, DateTime EntryDate);
