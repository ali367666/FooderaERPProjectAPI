namespace Application.StoreMode.Reports.Models;

public record SaleDetailRow(
    int SaleId, string DocumentNo, DateTime CreatedAtUtc, int? CustomerId, string? CustomerName, int RegisterId, string RegisterName,
    int ProductId, string ProductName, int? SupplierId, string? SupplierName,
    decimal Quantity, decimal Gross, decimal LineTotal, decimal Cost);
