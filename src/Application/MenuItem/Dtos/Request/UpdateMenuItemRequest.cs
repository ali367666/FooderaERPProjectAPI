using Domain.Enums;

namespace Application.MenuItems.Dtos;

public class UpdateMenuItemRequest
{
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal Price { get; set; }
    public string? Portion { get; set; }
    public int MenuCategoryId { get; set; }
    public PreparationType PreparationType { get; set; }
    public bool IsActive { get; set; }

    public int ItemTypeId { get; set; }
    public int UnitId { get; set; } = 1;
    public decimal? VatPercent { get; set; }
    public string? Barcode { get; set; }
    public string? Brand { get; set; }
    public bool ResetWeightCode { get; set; }

    public decimal? StationPrice { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? PackagePrice { get; set; }
    public decimal? SpecialPrice1 { get; set; }
    public decimal? SpecialPrice2 { get; set; }
    public decimal? SpecialPrice3 { get; set; }
    public decimal? SpecialPrice4 { get; set; }
    public decimal? SpecialPrice5 { get; set; }
    /// <summary>Banquet-menu price; a product that has one is on the banquet menu.</summary>
    public decimal? BanquetPrice { get; set; }

    public bool HideFromPosSearch { get; set; }
    public bool HideBarcode { get; set; }
    public bool ExcludeFromDiscount { get; set; }
    public bool SkipTaxCalculation { get; set; }
    public bool IsTimeBased { get; set; }
    public bool AllowQuantityPromptOverride { get; set; }
    public int? PrinterId { get; set; }
    public int? SetPrinterId { get; set; }

    public bool IsSet { get; set; }
    public List<SetComponentInput> SetComponents { get; set; } = new();

    public int? StockItemId { get; set; }

    /// <summary>The branches whose menu has the product; empty = every branch, not sent = unchanged.</summary>
    public List<int>? RestaurantIds { get; set; }

    /// <summary>The sizes the product is sold in; not sent = unchanged, empty = none.</summary>
    public List<MenuItemVariantInput>? Variants { get; set; }
}
