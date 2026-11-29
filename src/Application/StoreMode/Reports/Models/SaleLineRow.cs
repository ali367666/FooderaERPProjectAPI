namespace Application.StoreMode.Reports.Models;

public record SaleLineRow(
    int SaleId, DateTime CreatedAtUtc, int? CashierUserId, int RegisterId, string RegisterName, int RestaurantId, int WarehouseId,
    int ProductId, string ProductName, int? CategoryId, string? CategoryName,
    decimal Quantity, decimal Gross, decimal Discount, decimal LineTotal, decimal Vat, decimal Cost);
