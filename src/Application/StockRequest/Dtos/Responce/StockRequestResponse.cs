using Domain.Enums;

namespace Application.StockRequests.Dtos.Response;

public class StockRequestResponse
{
    public int Id { get; set; }
    public int CompanyId { get; set; }

    public int RequestingWarehouseId { get; set; }
    public string RequestingWarehouseName { get; set; } = default!;

    public int SupplyingWarehouseId { get; set; }
    public string SupplyingWarehouseName { get; set; } = default!;

    public StockRequestStatus Status { get; set; }
    public string? Note { get; set; }

    public List<StockRequestLineResponse> Lines { get; set; } = new();

    public DateTime CreatedAtUtc { get; set; }
    /// <summary>"SR-000001", from the id.</summary>
    public string DocumentNo { get; set; } = string.Empty;
    /// <summary>Supply when the goods come from a head-office warehouse, otherwise Transfer.</summary>
    public string RequestType { get; set; } = "Transfer";
    public string? RequestedByUserName { get; set; }
    public int LineCount { get; set; }
}