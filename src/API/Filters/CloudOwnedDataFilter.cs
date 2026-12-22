using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Queries.GetSyncStatus;
using MediatR;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace API.Filters;

/// <summary>
/// On a restaurant's server that is connected to the cloud, menu, staff, tables and settings are changed in the cloud:
/// a change made here would be overwritten by the next download. Selling is not touched.
/// </summary>
public class CloudOwnedDataFilter : IAsyncActionFilter
{
    private static readonly HashSet<string> Controllers = new(StringComparer.OrdinalIgnoreCase)
    {
        "Company", "CompanySettings", "CompanyData", "CompanyDeposits", "Restaurant",
        "RestaurantSections", "RestaurantTables", "Users", "Roles", "UserRoles", "Employees", "EmployeeLeaves",
        "Departments", "Positions", "MenuCategories", "MenuItems", "MenuItemRecipes", "MenuItemTypes", "Discounts",
        "StockCategory", "StockItem", "Warehouses", "CounterpartyCategories", "PrinterStationTypes",
    };

    // Writes of those controllers that are part of selling.
    private static readonly HashSet<string> SellingDiscountActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "ApplyToOrder", "RemoveFromOrder", "SetManual",
    };

    // Writes to the cloud's data that sit in controllers otherwise used for selling.
    private static readonly HashSet<string> OtherActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "CashMovements.AddCategory", "CashMovements.DeleteCategory", "Profile.UploadAvatar", "Profile.RemoveAvatar", "Profile.Update", "Profile.ChangePassword",
    };

    private readonly IMediator _mediator;
    private readonly ICloudDataGuard _guard;

    public CloudOwnedDataFilter(IMediator mediator, ICloudDataGuard guard)
    {
        _mediator = mediator;
        _guard = guard;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var method = context.HttpContext.Request.Method;
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method)
            && context.ActionDescriptor is ControllerActionDescriptor action
            && (Controllers.Contains(action.ControllerName)
                || OtherActions.Contains($"{action.ControllerName}.{action.ActionName}"))
            && !(action.ControllerName == "Discounts" && SellingDiscountActions.Contains(action.ActionName)))
        {
            var status = await _mediator.Send(new GetSyncStatusQuery());
            if (status is { IsLocal: true, IsConnected: true })
            {
                // Editing a dish is how its printer is chosen, which belongs to the restaurant: let it in, and let
                // nothing else change while it is saved.
                if (action.ControllerName == "MenuItems" && action.ActionName == "Update")
                    _guard.OwnColumnsOnly = true;
                else
                    throw new BadRequestException(
                        "Bu restoran buluda qoşulub: bu məlumat yalnız buluddakı paneldən dəyişdirilir.");
            }
        }

        await next();
    }
}
