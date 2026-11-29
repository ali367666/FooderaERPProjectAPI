using Domain.Enums;

namespace Application.StoreMode.Reports.Models;

public record SaleHeaderRow(
    int SaleId, DateTime CreatedAtUtc, StoreSaleStatus Status, decimal Total, int? CashierUserId, int RegisterId,
    List<(StorePaymentMethod Method, decimal Amount)> Payments, decimal ChangeAmount);
