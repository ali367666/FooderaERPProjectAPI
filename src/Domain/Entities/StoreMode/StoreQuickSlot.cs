using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>One of the 50 quick-sale buttons of a till: a product shown as a big button, with an optional own label and colour.</summary>
public class StoreQuickSlot : CompanyEntity<int>
{
    public int StoreCashRegisterId { get; set; }
    public StoreCashRegister StoreCashRegister { get; set; } = default!;

    /// <summary>1 to 50.</summary>
    public int SlotNumber { get; set; }

    public int? StoreProductId { get; set; }
    public StoreProduct? StoreProduct { get; set; }

    public string? Label { get; set; }
    public string? Color { get; set; }
}
