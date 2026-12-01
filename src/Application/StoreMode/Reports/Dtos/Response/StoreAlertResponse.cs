namespace Application.StoreMode.Reports.Dtos.Response;

public class StoreAlertResponse
{
    /// <summary>LowStock, ShiftOpenTooLong, SupplierOverdue, CustomerOverdue or TransferStuck.</summary>
    public string Kind { get; set; } = default!;
    public string Title { get; set; } = default!;
    public string Message { get; set; } = default!;

    /// <summary>info, warning or danger.</summary>
    public string Severity { get; set; } = "warning";

    /// <summary>The screen to open for it, e.g. /store/stock.</summary>
    public string? Link { get; set; }
}
