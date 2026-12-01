namespace Application.StoreMode.Dtos.Response;

public class StoreExchangeResponse
{
    public StoreReturnResponse Return { get; set; } = default!;
    public StoreSaleResponse Sale { get; set; } = default!;
}
