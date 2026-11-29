namespace Application.StoreMode.Reports.Models;

public record CashLedger(List<(int Id, string Name)> Registers, List<CashEventRow> Events);
