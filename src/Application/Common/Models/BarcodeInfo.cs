namespace Application.Common.Models;

public record BarcodeInfo(string Source, string Name, int Type, int Unit, bool ExistsInCompany, int? ExistingStockItemId);
