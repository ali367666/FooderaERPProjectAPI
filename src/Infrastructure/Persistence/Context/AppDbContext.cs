using Domain.Common;
using Domain.Entities;
using Domain.Entities.WarehouseAndStock;
using Domain.Entities.StoreMode;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Persistence.Configurations;

namespace Infrastructure.Persistence.Context;

public class AppDbContext : IdentityDbContext<User, AppRole, int>
{
    // PostgreSQL's timestamptz accepts only UTC values, and every timestamp this app stores is UTC
    // (written with DateTime.UtcNow). Writing: a local time is converted, an unspecified one is
    // taken as UTC. Reading: values are tagged Utc so System.Text.Json adds the "Z" suffix —
    // otherwise clients in non-UTC timezones (e.g. Azerbaijan, UTC+4) read them as local time.
    private static DateTime ToUtc(DateTime v) =>
        v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc);

    private static readonly ValueConverter<DateTime, DateTime> UtcDateTimeConverter = new(
        v => ToUtc(v),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private static readonly ValueConverter<DateTime?, DateTime?> UtcNullableDateTimeConverter = new(
        v => v.HasValue ? ToUtc(v.Value) : v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }


    // Core entities
    public DbSet<Company> Companies { get; set; } = null!;
    public DbSet<CompanySettings> CompanySettings { get; set; } = null!;
    public DbSet<CompanyEmailSettings> CompanyEmailSettings { get; set; } = null!;
    public DbSet<RestaurantSettings> RestaurantSettings { get; set; } = null!;
    public DbSet<RestaurantSection> RestaurantSections { get; set; } = null!;
    public DbSet<Printer> Printers { get; set; } = null!;
    public DbSet<FiscalDevice> FiscalDevices { get; set; } = null!;
    public DbSet<ScaleDevice> ScaleDevices { get; set; } = null!;
    public DbSet<Workstation> Workstations { get; set; } = null!;
    public DbSet<Domain.Entities.Sync.DataResetMark> DataResetMarks { get; set; } = null!;
    public DbSet<DeliveryIntegration> DeliveryIntegrations { get; set; } = null!;
    public DbSet<CashMovement> CashMovements { get; set; } = null!;
    public DbSet<QrMenuScan> QrMenuScans { get; set; } = null!;
    public DbSet<CashExpenseCategory> CashExpenseCategories { get; set; } = null!;
    public DbSet<EmployeeLeave> EmployeeLeaves { get; set; } = null!;
    public DbSet<FinanceEntry> FinanceEntries { get; set; } = null!;
    public DbSet<SaleReturn> SaleReturns { get; set; } = null!;
    public DbSet<OrderCancellation> OrderCancellations { get; set; } = null!;
    public DbSet<CompanyLicense> CompanyLicenses { get; set; } = null!;
    public DbSet<LicensePayment> LicensePayments { get; set; } = null!;
    public DbSet<TrustedDevice> TrustedDevices { get; set; } = null!;
    public DbSet<KnownPosTerminal> KnownPosTerminals { get; set; } = null!;
    public DbSet<DeviceRegistrationCode> DeviceRegistrationCodes { get; set; } = null!;
    public DbSet<SaleReturnLine> SaleReturnLines { get; set; } = null!;
    public DbSet<PrinterStationType> PrinterStationTypes { get; set; } = null!;
    public DbSet<Counterparty> Counterparties { get; set; } = null!;
    public DbSet<CounterpartyDebtEntry> CounterpartyDebtEntries { get; set; } = null!;
    public DbSet<CounterpartyCategory> CounterpartyCategories { get; set; } = null!;
    public DbSet<MenuItemType> MenuItemTypes { get; set; } = null!;
    public DbSet<MenuItemSetComponent> MenuItemSetComponents { get; set; } = null!;
    public DbSet<Shift> Shifts { get; set; } = null!;
    public DbSet<Restaurant> Restaurants { get; set; } = null!;
    public DbSet<Reservation> Reservations { get; set; } = null!;
    public DbSet<OrderTable> OrderTables { get; set; } = null!;
    public DbSet<ReservationTable> ReservationTables { get; set; } = null!;
    public DbSet<Discount> Discounts { get; set; } = null!;

    // Stock system
    public DbSet<StockCategory> Categories { get; set; } = null!;
    public DbSet<StockItem> StockItems { get; set; } = null!;
    public DbSet<BarcodeCatalogEntry> BarcodeCatalog { get; set; } = null!;
    public DbSet<StockMovement> StockMovements { get; set; } = null!;
    public DbSet<MenuItemRecipeLine> MenuItemRecipeLines { get; set; } = null!;
    public DbSet<StockPurchase> StockPurchases { get; set; } = null!;
    public DbSet<StockPurchaseLine> StockPurchaseLines { get; set; } = null!;
    public DbSet<StockPurchasePayment> StockPurchasePayments { get; set; } = null!;
    public DbSet<StockPurchaseReturn> StockPurchaseReturns { get; set; } = null!;
    public DbSet<StockPurchaseReturnLine> StockPurchaseReturnLines { get; set; } = null!;
    public DbSet<StockWriteOff> StockWriteOffs { get; set; } = null!;
    public DbSet<CompanyDeposit> CompanyDeposits { get; set; } = null!;

    // Store mode (mağaza rejimi): a separate catalog, stock ledger and sales, independent of the restaurant tables.
    public DbSet<StoreCategory> StoreCategories { get; set; } = null!;
    public DbSet<StoreProduct> StoreProducts { get; set; } = null!;
    public DbSet<StoreProductBarcode> StoreProductBarcodes { get; set; } = null!;
    public DbSet<StoreStockBalance> StoreStockBalances { get; set; } = null!;
    public DbSet<StoreStockMovement> StoreStockMovements { get; set; } = null!;
    public DbSet<StoreCostLayer> StoreCostLayers { get; set; } = null!;
    public DbSet<StoreExpenseItem> StoreExpenseItems { get; set; } = null!;
    public DbSet<StoreExpense> StoreExpenses { get; set; } = null!;
    public DbSet<StoreExpenseLine> StoreExpenseLines { get; set; } = null!;
    public DbSet<StoreSettings> StoreSettings { get; set; } = null!;
    public DbSet<StoreCashRegister> StoreCashRegisters { get; set; } = null!;
    public DbSet<StoreCashShift> StoreCashShifts { get; set; } = null!;
    public DbSet<StoreCashMovement> StoreCashMovements { get; set; } = null!;
    public DbSet<StoreSale> StoreSales { get; set; } = null!;
    public DbSet<StoreSaleLine> StoreSaleLines { get; set; } = null!;
    public DbSet<StoreSalePayment> StoreSalePayments { get; set; } = null!;
    public DbSet<StoreQuickSlot> StoreQuickSlots { get; set; } = null!;
    public DbSet<StoreHeldSale> StoreHeldSales { get; set; } = null!;
    public DbSet<StoreSerialUnit> StoreSerialUnits { get; set; } = null!;
    public DbSet<StoreSerialEvent> StoreSerialEvents { get; set; } = null!;
    public DbSet<StoreApprovalLog> StoreApprovalLogs { get; set; } = null!;
    public DbSet<StoreSaleReturn> StoreSaleReturns { get; set; } = null!;
    public DbSet<StoreSaleReturnLine> StoreSaleReturnLines { get; set; } = null!;
    public DbSet<StoreSupplier> StoreSuppliers { get; set; } = null!;
    public DbSet<StorePurchase> StorePurchases { get; set; } = null!;
    public DbSet<StorePurchaseLine> StorePurchaseLines { get; set; } = null!;
    public DbSet<StorePurchaseReturn> StorePurchaseReturns { get; set; } = null!;
    public DbSet<StorePurchaseReturnLine> StorePurchaseReturnLines { get; set; } = null!;
    public DbSet<StoreSupplierPayment> StoreSupplierPayments { get; set; } = null!;
    public DbSet<StorePaymentAllocation> StorePaymentAllocations { get; set; } = null!;
    public DbSet<StoreLedgerEntry> StoreLedgerEntries { get; set; } = null!;
    public DbSet<StorePriceHistory> StorePriceHistories { get; set; } = null!;
    public DbSet<StoreInventory> StoreInventories { get; set; } = null!;
    public DbSet<StoreInventoryLine> StoreInventoryLines { get; set; } = null!;
    public DbSet<StoreTransfer> StoreTransfers { get; set; } = null!;
    public DbSet<StoreTransferLine> StoreTransferLines { get; set; } = null!;
    public DbSet<StoreCustomer> StoreCustomers { get; set; } = null!;
    public DbSet<StoreBonusEntry> StoreBonusEntries { get; set; } = null!;
    public DbSet<StoreSyncOperation> StoreSyncOperations { get; set; } = null!;
    public DbSet<Domain.Entities.StoreMode.StoreDeletionMark> StoreDeletionMarks { get; set; } = null!;
    public DbSet<Domain.Entities.PlatformContact> PlatformContacts { get; set; } = null!;
    public DbSet<StoreUserBranch> StoreUserBranches { get; set; } = null!;
    public DbSet<MenuItemBranch> MenuItemBranches { get; set; } = null!;
    public DbSet<StoreBranchPrice> StoreBranchPrices { get; set; } = null!;
    public DbSet<StoreCustomerPayment> StoreCustomerPayments { get; set; } = null!;

    // Warehouse
    public DbSet<Warehouse> Warehouses { get; set; } = null!;
    public DbSet<WarehouseStockDocument> WarehouseStockDocuments { get; set; } = null!;
    public DbSet<WarehouseStockLine> WarehouseStockLines { get; set; } = null!;
    public DbSet<WarehouseStock> WarehouseStocks { get; set; } = null!;

    // Request system
    public DbSet<StockRequest> StockRequests { get; set; } = null!;
    public DbSet<StockRequestLine> StockRequestLines { get; set; } = null!;

    //Loggin system
    public DbSet<AuditLog> AuditLogs { get; set; } = null!;

    public DbSet<Department> Departments { get; set; } = null!;
    public DbSet<Employee> Employees { get; set; } = null!;
    public DbSet<Position> Positions { get; set; } = null!;

    public DbSet<MenuCategory> MenuCategories { get; set; } = null!;
    public DbSet<MenuItem> MenuItems { get; set; } = null!;
    public DbSet<Order> Orders { get; set; } = null!;
    public DbSet<OrderLine> OrderLines { get; set; } = null!;
    public DbSet<OrderPayment> OrderPayments { get; set; } = null!;
    public DbSet<OrderPaymentLine> OrderPaymentLines { get; set; } = null!;
    public DbSet<RestaurantTable> RestaurantTables { get; set; } = null!;
    public DbSet<PublicMenuSnapshot> PublicMenuSnapshots { get; set; } = null!;
    public DbSet<RefreshToken> RefreshTokens { get; set; } = null!;
    public DbSet<Notification> Notifications { get; set; } = null!;
    public DbSet<Permission> Permissions { get; set; } = null!;
    public DbSet<RolePermission> RolePermissions { get; set; } = null!;
    public DbSet<UserPermission> UserPermissions { get; set; } = null!;
    public DbSet<MenuItemVariant> MenuItemVariants { get; set; } = null!;

    // Sync between a restaurant's own server and the cloud (docs/offline/Design.md)
    public DbSet<Domain.Entities.Sync.BranchServer> BranchServers { get; set; } = null!;
    public DbSet<Domain.Entities.Sync.BranchPairingCode> BranchPairingCodes { get; set; } = null!;
    public DbSet<Domain.Entities.Sync.SyncIdBlock> SyncIdBlocks { get; set; } = null!;
    public DbSet<Domain.Entities.Sync.SyncState> SyncStates { get; set; } = null!;
    public DbSet<SecretKey> SecretKeys { get; set; } = null!;
    public DbSet<Domain.Entities.Sync.SyncIdRange> SyncIdRanges { get; set; } = null!;
    public DbSet<Domain.Entities.Sync.SyncOutboxEntry> SyncOutboxEntries { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // IdentityDbContext gives AspNetRoles.NormalizedName a single-column unique index, which
        // would block every company from having its own "Admin"/"Waiter"/etc. role. Replace it
        // with a composite unique index scoped by company (CompanyId = null for the global
        // SuperAdmin/template roles, so those still can't collide with each other either).
        modelBuilder.Entity<AppRole>(b =>
        {
            b.HasIndex(r => r.NormalizedName).IsUnique(false);
            b.HasIndex(r => new { r.CompanyId, r.NormalizedName })
                .IsUnique()
                .HasDatabaseName("IX_AspNetRoles_CompanyId_NormalizedName");
        });

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        modelBuilder.Entity<RestaurantTable>(b =>
        {
            b.Property(t => t.QrToken).HasMaxLength(32);
            b.HasIndex(t => t.QrToken).IsUnique().HasFilter("\"QrToken\" IS NOT NULL");
        });

        // A deleted row must not keep its name, code or number from a new one.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(ISoftDeletable).IsAssignableFrom(t.ClrType)))
        {
            foreach (var index in entityType.GetIndexes().Where(i => i.IsUnique))
            {
                const string alive = "\"IsDeleted\" = false";
                var filter = index.GetFilter();
                index.SetFilter(filter is null ? alive : $"({filter}) AND {alive}");
            }
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime))
                {
                    property.SetValueConverter(UtcDateTimeConverter);
                }
                else if (property.ClrType == typeof(DateTime?))
                {
                    property.SetValueConverter(UtcNullableDateTimeConverter);
                }
            }
        }
    }
}