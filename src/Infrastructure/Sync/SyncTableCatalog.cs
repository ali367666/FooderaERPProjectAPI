namespace Infrastructure.Sync;

/// <summary>
/// Who owns each table (docs/offline/Design.md §3): every row has one side that changes it. A new table must be put
/// into one of these lists, otherwise it is neither synced nor given ids of its own.
/// The store module ("Store…" tables) is not part of the first version.
/// </summary>
public static class SyncTableCatalog
{
    /// <summary>Changed only in the cloud, copied down to the restaurant.</summary>
    public static readonly IReadOnlySet<string> CloudOwned = new HashSet<string>
    {
        "AspNetRoles", "AspNetRoleClaims", "AspNetUsers", "AspNetUserClaims", "AspNetUserLogins",
        "AspNetUserRoles", "UserPermissions", "Permissions", "RolePermissions", "Companies", "Restaurants", "RestaurantSettings",
        "RestaurantSections", "CompanySettings", "Departments", "Positions", "Employees", "EmployeeLeaves",
        "MenuCategories", "MenuItemTypes", "MenuItems", "MenuItemBranches", "MenuItemVariants", "MenuItemRecipeLines",
        "MenuItemSetComponents", "Discounts", "Categories", "StockItems", "Warehouses",
        "CashExpenseCategories", "CounterpartyCategories", "PrinterStationTypes",
        // Our own contacts (one row, the same for every company): the POS sign-in screen of a restaurant's server shows the phone.
        "PlatformContacts",
    };

    /// <summary>Written by the restaurant, sent up to the cloud.</summary>
    public static readonly IReadOnlySet<string> BranchOwned = new HashSet<string>
    {
        "Orders", "OrderLines", "OrderPayments", "OrderPaymentLines", "OrderTables", "OrderCancellations",
        "SaleReturns", "SaleReturnLines", "Shifts", "CashMovements", "FinanceEntries", "Reservations",
        "ReservationTables", "CounterpartyDebtEntries", "WarehouseStocks", "WarehouseStockDocuments",
        "WarehouseStockLines", "StockMovements", "StockPurchases", "StockPurchaseLines",
        "StockPurchasePayments", "StockPurchaseReturns", "StockPurchaseReturnLines", "StockWriteOffs",
        "StockRequests", "StockRequestLines", "Printers", "ScaleDevices", "FiscalDevices", "Workstations",
        "AuditLogs", "Notifications",
    };

    /// <summary>Set up in the cloud, but the restaurant adds rows of its own (quick-sale tables, new customers).</summary>
    public static readonly IReadOnlySet<string> Shared = new HashSet<string>
    {
        "RestaurantTables", "Counterparties",
    };

    /// <summary>Stays on the restaurant's server.</summary>
    public static readonly IReadOnlySet<string> LocalOnly = new HashSet<string>
    {
        "AspNetUserTokens", "RefreshTokens", "KnownPosTerminals", "SyncStates", "SyncIdRanges",
        "SyncOutboxEntries", "SecretKeys",
    };

    /// <summary>Stays in the cloud.</summary>
    public static readonly IReadOnlySet<string> CloudOnly = new HashSet<string>
    {
        "BarcodeCatalog", "CompanyDeposits", "CompanyLicenses", "CompanyEmailSettings",
        "LicensePayments", "TrustedDevices", "DeviceRegistrationCodes", "DeliveryIntegrations",
        "PublicMenuSnapshots", "QrMenuScans", "BranchServers", "BranchPairingCodes", "SyncIdBlocks", "DataResetMarks",
    };

    /// <summary>Tables where a restaurant's server creates rows that reach the cloud: these need id blocks.</summary>
    public static readonly IReadOnlyList<string> NeedingIdBlocks =
        BranchOwned.Concat(Shared).Order(StringComparer.Ordinal).ToList();

    /// <summary>What the restaurant downloads (cloud-owned and shared), a table always after the ones it points at.</summary>
    public static readonly IReadOnlyList<string> Downloaded = new[]
    {
        "Companies", "Permissions", "Restaurants", "RestaurantSettings", "Warehouses", "AspNetRoles",
        "AspNetRoleClaims", "RolePermissions", "AspNetUsers", "AspNetUserClaims", "AspNetUserLogins",
        "AspNetUserRoles", "UserPermissions", "CompanySettings", "Departments", "Positions", "Employees", "EmployeeLeaves",
        "RestaurantSections", "RestaurantTables", "CounterpartyCategories", "Counterparties", "Categories",
        "StockItems", "CashExpenseCategories", "PrinterStationTypes", "Discounts", "MenuCategories",
        "MenuItemTypes", "MenuItems", "MenuItemBranches", "MenuItemVariants", "MenuItemRecipeLines", "MenuItemSetComponents",
        "PlatformContacts",
    };

    /// <summary>Columns of the cloud's rows that the restaurant works out and reports up (the cost of goods).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> ReportedColumns = new Dictionary<string, string[]>
    {
        ["StockItems"] = new[] { "LastPurchasePriceAzn", "AverageCostAzn" },
    };

    /// <summary>Columns the restaurant changes itself: a download does not overwrite them.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> KeptColumns = new Dictionary<string, string[]>
    {
        ["AspNetUsers"] = new[] { "AccessFailedCount", "LockoutEnd" },
        ["RestaurantTables"] = new[] { "IsOccupied" },
        ["Counterparties"] = new[] { "CurrentDebtAmount" },
        ["Discounts"] = new[] { "UsedCount" },
        ["StockItems"] = new[] { "LastPurchasePriceAzn", "AverageCostAzn" },
        // Printers are set up on the restaurant's server, so it also says which printer a dish goes to.
        ["MenuItems"] = new[] { "PrinterId", "SetPrinterId" },
    };
}
