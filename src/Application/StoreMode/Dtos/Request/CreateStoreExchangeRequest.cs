namespace Application.StoreMode.Dtos.Request;

/// <summary>An exchange: goods come back and new goods are sold in one step; the price difference is paid or refunded.</summary>
public class CreateStoreExchangeRequest
{
    public CreateStoreReturnRequest Return { get; set; } = default!;
    public CreateStoreSaleRequest NewSale { get; set; } = default!;
}
