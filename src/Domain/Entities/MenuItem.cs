using Domain.Common;
using Domain.Enums;
using Domain.Entities.WarehouseAndStock;

namespace Domain.Entities;

public class MenuItem : CompanyEntity<int>, Domain.Common.ISoftDeletable
{
    public bool IsDeleted { get; set; }

    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }

    public decimal Price { get; set; }
    public string? Portion { get; set; }

    public bool IsActive { get; set; } = true;

    public PreparationType PreparationType { get; set; } = PreparationType.Kitchen;

    public int MenuCategoryId { get; set; }
    public MenuCategory MenuCategory { get; set; } = default!;

    // Ümumi
    public int ItemTypeId { get; set; }
    public MenuItemType ItemType { get; set; } = default!;
    public int UnitId { get; set; } = (int)UnitOfMeasure.Piece;
    public decimal? VatPercent { get; set; }
    public string? WeightCode { get; set; }
    public string? Barcode { get; set; }
    public string? Brand { get; set; }

    // Qiymətlər
    public decimal? StationPrice { get; set; }
    public decimal? PurchasePrice { get; set; }
    public decimal? PackagePrice { get; set; }
    public decimal? SpecialPrice1 { get; set; }
    public decimal? SpecialPrice2 { get; set; }
    public decimal? SpecialPrice3 { get; set; }
    public decimal? SpecialPrice4 { get; set; }
    public decimal? SpecialPrice5 { get; set; }

    /// <summary>
    /// Banquet-menu price. A product with a banquet price is part of the banquet menu; a banquet
    /// order sells only those products, always at this price.
    /// </summary>
    public decimal? BanquetPrice { get; set; }

    // Davranış
    public bool HideFromPosSearch { get; set; }
    public bool HideBarcode { get; set; }
    public bool ExcludeFromDiscount { get; set; }
    public bool SkipTaxCalculation { get; set; }
    public bool IsTimeBased { get; set; }
    public bool AllowQuantityPromptOverride { get; set; }
    public int? PrinterId { get; set; }
    public Printer? Printer { get; set; }

    /// <summary>Printer used for this item's own ticket specifically when IsSet is true —
    /// overrides PrinterId for the set's header line (its component lines still route via their
    /// own MenuItem's PrinterId). Falls back to PrinterId when not set.</summary>
    public int? SetPrinterId { get; set; }
    public Printer? SetPrinter { get; set; }

    // Cari stok
    public int? StockItemId { get; set; }
    public WarehouseAndStock.StockItem? StockItem { get; set; }

    // SET (bundle)
    public bool IsSet { get; set; }
    public ICollection<MenuItemSetComponent> SetComponents { get; set; } = new List<MenuItemSetComponent>();

    public ICollection<OrderLine> OrderLines { get; set; } = new List<OrderLine>();
    public ICollection<MenuItemRecipeLine> RecipeLines { get; set; } = new List<MenuItemRecipeLine>();

    /// <summary>The branches whose menu has it; empty = every branch.</summary>
    public ICollection<MenuItemBranch> Branches { get; set; } = new List<MenuItemBranch>();

    /// <summary>The sizes the product is sold in; none = sold as it is, at Price.</summary>
    public ICollection<MenuItemVariant> Variants { get; set; } = new List<MenuItemVariant>();

    public bool HasVariants => Variants.Any(v => v.IsActive);

    public bool IsSoldIn(int restaurantId) => Branches.Count == 0 || Branches.Any(b => b.RestaurantId == restaurantId);
}
