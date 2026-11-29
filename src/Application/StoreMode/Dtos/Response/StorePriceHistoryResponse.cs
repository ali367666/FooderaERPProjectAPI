using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StorePriceHistoryResponse
{
    public StorePriceType PriceType { get; set; }
    public string PriceTypeName { get; set; } = default!;
    public decimal? OldPrice { get; set; }
    public decimal NewPrice { get; set; }
    public DateTime EffectiveFromUtc { get; set; }
    public string? ChangedByName { get; set; }
    public string? Reason { get; set; }
}
