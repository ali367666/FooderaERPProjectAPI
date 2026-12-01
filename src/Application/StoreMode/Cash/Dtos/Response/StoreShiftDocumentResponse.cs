using Application.StoreMode.Dtos.Response;

namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreShiftDocumentResponse
{
    /// <summary>"Növbə sənədi".</summary>
    public string Name { get; set; } = default!;

    /// <summary>The document's code (NV-000123).</summary>
    public string Code { get; set; } = default!;

    public StoreShiftReportResponse Report { get; set; } = default!;

    /// <summary>How many different products and how many pieces were sold (cancelled sales left out).</summary>
    public int ProductKinds { get; set; }
    public decimal SoldQuantity { get; set; }
    public decimal ReturnedQuantity { get; set; }

    public List<StoreShiftDocumentProductResponse> Products { get; set; } = new();
    public List<StoreShiftDocumentSaleResponse> Sales { get; set; } = new();
    public List<StoreShiftDocumentReturnResponse> Returns { get; set; } = new();
    public List<StoreShiftDocumentApprovalResponse> Approvals { get; set; } = new();
}
