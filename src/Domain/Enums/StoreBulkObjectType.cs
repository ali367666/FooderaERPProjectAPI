namespace Domain.Enums;

/// <summary>
/// What the bulk processing page works on. Catalogs are below 100, documents above. Products and categories are
/// left out on purpose: they are never deleted from there.
/// </summary>
public enum StoreBulkObjectType
{
    Users = 1,
    Customers = 2,
    Suppliers = 3,
    CashRegisters = 4,
    ExpenseItems = 5,
    Scales = 6,

    Sales = 101,
    SaleReturns = 102,
    Purchases = 103,
    PurchaseReturns = 104,
    Transfers = 105,
    Inventories = 106,
    Expenses = 107,
    CustomerPayments = 108,
    SupplierPayments = 109
}
