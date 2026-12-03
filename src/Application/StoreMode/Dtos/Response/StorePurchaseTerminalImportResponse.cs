namespace Application.StoreMode.Dtos.Response;

/// <summary>What came of unloading a data-collection terminal: the draft purchase and the rows that could not be used.</summary>
public class StorePurchaseTerminalImportResponse
{
    /// <summary>The draft purchase made from the terminal's rows; null when no row could be used.</summary>
    public StorePurchaseResponse? Purchase { get; set; }

    /// <summary>Rows of the file that became purchase lines (the same product on several rows counts once).</summary>
    public int Lines { get; set; }

    /// <summary>Rows that were left out, each with the line number and the reason.</summary>
    public List<string> Skipped { get; set; } = new();
}
