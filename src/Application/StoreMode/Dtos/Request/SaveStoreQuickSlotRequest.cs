namespace Application.StoreMode.Dtos.Request;

public class SaveStoreQuickSlotRequest
{
    /// <summary>1 to 50.</summary>
    public int SlotNumber { get; set; }

    /// <summary>Null (or no product) empties the slot.</summary>
    public int? ProductId { get; set; }
    public string? Label { get; set; }
    public string? Color { get; set; }
}
