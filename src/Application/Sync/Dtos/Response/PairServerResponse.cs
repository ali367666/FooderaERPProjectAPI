namespace Application.Sync.Dtos.Response;

public class PairServerResponse
{
    public int BranchServerId { get; set; }
    public string Token { get; set; } = default!;
    public int CompanyId { get; set; }
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = default!;
    /// <summary>The key of this company's staff codes, so that the server reads the ones it downloads.</summary>
    public string? StaffKey { get; set; }
    public List<IdBlockResponse> IdBlocks { get; set; } = new();
}
