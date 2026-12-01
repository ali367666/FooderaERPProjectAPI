namespace Application.StoreMode.Cash.Dtos.Request;

public class ReopenStoreShiftRequest
{
    /// <summary>Why a closed shift is opened again; it is kept in the shift note and in the audit log.</summary>
    public string Reason { get; set; } = default!;
}
