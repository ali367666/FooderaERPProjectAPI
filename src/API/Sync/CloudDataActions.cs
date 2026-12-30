using Microsoft.AspNetCore.Mvc.Controllers;

namespace API.Sync;

/// <summary>
/// The actions that change the cloud's data (menu, staff, tables, settings). On a restaurant's server connected to
/// the cloud they are done there; selling is not among them.
/// </summary>
public static class CloudDataActions
{
    private static readonly HashSet<string> Controllers = new(StringComparer.OrdinalIgnoreCase)
    {
        "CompanySettings", "Restaurant", "RestaurantSections", "RestaurantTables", "Users", "Roles", "UserRoles",
        "Employees", "EmployeeLeaves", "Departments", "Positions", "MenuCategories", "MenuItems", "MenuItemRecipes",
        "MenuItemTypes", "Discounts", "StockCategory", "StockItem", "Warehouses", "CounterpartyCategories",
        "PrinterStationTypes",
        // The reset is made in the cloud; the restaurant's server then clears its own records (DataResetMark).
        "CompanyData",
    };

    // Writes of those controllers that are part of selling.
    private static readonly HashSet<string> SellingDiscountActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "ApplyToOrder", "RemoveFromOrder", "SetManual",
    };

    // Writes to the cloud's data that sit in controllers otherwise used for something else.
    private static readonly HashSet<string> OtherActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "Company.Update", "CashMovements.AddCategory", "CashMovements.DeleteCategory",
        "Profile.UploadAvatar", "Profile.RemoveAvatar", "Profile.Update", "Profile.ChangePassword", "Files.Upload",
    };

    // Whole companies and money paid to the platform: done on the cloud's own panel only.
    private static readonly HashSet<string> CloudPanelOnly = new(StringComparer.OrdinalIgnoreCase)
    {
        "Company", "CompanyDeposits",
    };

    // Changed on the restaurant's server while the cloud cannot be reached; see SyncTableCatalog.OfflineEditable.
    private static readonly HashSet<string> OfflineControllers = new(StringComparer.OrdinalIgnoreCase)
    {
        "MenuCategories", "MenuItems", "MenuItemRecipes", "MenuItemTypes", "RestaurantSections", "RestaurantTables",
        "Users", "Roles", "UserRoles", "Employees", "EmployeeLeaves", "Departments", "Positions", "CompanySettings",
        "Warehouses", "StockCategory", "StockItem", "Discounts", "CounterpartyCategories", "PrinterStationTypes",
    };

    private static readonly HashSet<string> OfflineActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "CashMovements.AddCategory", "CashMovements.DeleteCategory", "Restaurant.Update", "Restaurant.SetHeadOffice",
    };

    public static bool WorksOffline(ControllerActionDescriptor action) =>
        OfflineControllers.Contains(action.ControllerName)
        || OfflineActions.Contains($"{action.ControllerName}.{action.ActionName}");

    public static bool IsChange(HttpContext context) =>
        !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)
        && !HttpMethods.IsOptions(context.Request.Method);

    public static ControllerActionDescriptor? Of(HttpContext context) =>
        context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();

    public static bool CanBeForwarded(ControllerActionDescriptor action) =>
        (Controllers.Contains(action.ControllerName) || OtherActions.Contains($"{action.ControllerName}.{action.ActionName}"))
        && !(action.ControllerName == "Discounts" && SellingDiscountActions.Contains(action.ActionName));

    public static bool IsCloudPanelOnly(ControllerActionDescriptor action) =>
        CloudPanelOnly.Contains(action.ControllerName) && !CanBeForwarded(action);
}
