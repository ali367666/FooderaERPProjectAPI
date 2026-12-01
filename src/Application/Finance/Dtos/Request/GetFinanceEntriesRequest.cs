using Domain.Enums;

namespace Application.Finance.Dtos.Request;

public class GetFinanceEntriesRequest
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public int? RestaurantId { get; set; }
    public FinanceEntryType? Type { get; set; }
}
