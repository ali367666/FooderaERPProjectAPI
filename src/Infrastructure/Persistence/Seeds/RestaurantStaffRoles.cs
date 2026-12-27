using Domain.Constants;

namespace Infrastructure.Persistence.Seeds;

/// <summary>
/// What the waiter and the cashier of a new restaurant may do. Only the starting point: the platform and the company
/// super admins change it on the role permissions screen.
/// </summary>
public static class RestaurantStaffRoles
{
    // Orders.Add without Pos.EditProductInSale / Pos.DeleteProductInSale: a waiter corrects and removes only what is
    // not confirmed yet, and may still add more.
    private static readonly string[] Waiter =
    [
        AppPermissions.OrdersView, AppPermissions.OrdersCreate, AppPermissions.OrdersAdd,
        AppPermissions.PosPrintReceipt, AppPermissions.PosMoveTable,
        // Without it the till shows only the tables outside every hall: a restaurant with halls would see none.
        AppPermissions.PosChangeDepartment,
        // Needed to open the screens and to send the order to the kitchen.
        AppPermissions.PrinterView, AppPermissions.PrinterPrint,
        AppPermissions.MenuItemView, AppPermissions.MenuCategoryView,
        AppPermissions.RestaurantView, AppPermissions.RestaurantTableView, AppPermissions.RestaurantSectionView
    ];

    private static readonly string[] Cashier =
    [
        .. Waiter,
        AppPermissions.OrdersUpdate, AppPermissions.OrdersServe, AppPermissions.OrdersPay, AppPermissions.PaymentCreate,
        AppPermissions.PosEditProductInSale, AppPermissions.PosDeleteProductInSale, AppPermissions.PosDeleteOrder,
        AppPermissions.PosChangeWaiter, AppPermissions.PosZReport, AppPermissions.PosOpenShift,
        // A gift and a discount.
        AppPermissions.DiscountView, AppPermissions.DiscountApply,
        AppPermissions.ReceiptView, AppPermissions.ReceiptPrint, AppPermissions.ReceiptEditPayment,
        AppPermissions.ReservationView, AppPermissions.ReservationCreate, AppPermissions.ReservationUpdate,
        AppPermissions.ReservationDelete, AppPermissions.ReservationConfirm, AppPermissions.ReservationCancel,
        AppPermissions.CounterpartyView
    ];

    public static readonly IReadOnlyDictionary<string, string[]> Permissions = new Dictionary<string, string[]>
    {
        [AppRoles.Ofisiant] = Waiter,
        [AppRoles.Kassir] = Cashier
    };
}
