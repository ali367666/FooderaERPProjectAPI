using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreSerialEventResponse
{
    public StoreSerialEventType Type { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public string? DocumentType { get; set; }
    public string? DocumentNo { get; set; }
    public string? Note { get; set; }
}
