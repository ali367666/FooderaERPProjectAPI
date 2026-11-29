namespace Application.StoreMode.Reports.Models;

public record UnsoldProductRow(int ProductId, string ProductName, string? CategoryName, decimal Stock);
