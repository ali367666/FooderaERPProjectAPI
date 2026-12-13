namespace Application.Sync.Dtos.Response;

public class PairServerResponse
{
    public int BranchServerId { get; set; }
    public string Token { get; set; } = default!;
    public int CompanyId { get; set; }
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = default!;
    public List<IdBlockResponse> IdBlocks { get; set; } = new();
}
