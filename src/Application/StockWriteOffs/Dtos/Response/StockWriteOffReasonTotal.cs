using Domain.Enums;

namespace Application.StockWriteOffs.Dtos.Response;

public class StockWriteOffReasonTotal
{
    public StockWriteOffReason Reason { get; set; }
    public string ReasonName { get; set; } = default!;
    public int Count { get; set; }
    public decimal LossAzn { get; set; }
}
