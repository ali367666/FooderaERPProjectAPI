namespace Application.StoreMode.Dtos.Response;

// ---- Returns and exchange ------------------------------------------------------------------

public class StoreSaleForReturnResponse
{
    public StoreSaleResponse Sale { get; set; } = default!;
    public List<StoreReturnableLineResponse> Lines { get; set; } = new();
}
