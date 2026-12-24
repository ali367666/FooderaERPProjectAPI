using System.Reflection;
using Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace Tests;

/// <summary>
/// Looks at every controller in the API without starting it: who may call each action, that every named policy really exists, and that no two
/// actions answer the same URL. A forgotten attribute is a security hole, a misspelt policy is a 500 at run time, a route clash is an
/// ambiguous-match error - all three are cheap to catch here.
/// </summary>
public class ControllerSecurityTests
{
    private static readonly Assembly Api = typeof(API.Controllers.StockMovementsController).Assembly;

    private static IEnumerable<Type> Controllers() =>
        Api.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t) && t.IsPublic && t.Name.EndsWith("Controller"));

    private static IEnumerable<MethodInfo> Actions(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && m.GetCustomAttributes<NonActionAttribute>().Count() == 0
                && m.GetCustomAttributes().OfType<IActionHttpMethodProvider>().Any());

    private static IEnumerable<(Type Controller, MethodInfo Action)> AllActions() =>
        Controllers().SelectMany(c => Actions(c).Select(a => (c, a)));

    private static string Name((Type Controller, MethodInfo Action) x) => $"{x.Controller.Name}.{x.Action.Name}";

    private static bool HasAuthorize(MemberInfo m) => m.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();
    private static bool HasAnonymous(MemberInfo m) => m.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();

    // ---- who may call what ----

    [Fact]
    public void There_are_controllers_and_actions_to_check()
    {
        Assert.True(Controllers().Count() > 50);
        Assert.True(AllActions().Count() > 400);
    }

    [Fact]
    public void Every_action_is_either_protected_or_explicitly_anonymous()
    {
        var unguarded = AllActions()
            .Where(x => !HasAuthorize(x.Controller) && !HasAuthorize(x.Action) && !HasAnonymous(x.Controller) && !HasAnonymous(x.Action))
            .Select(Name)
            .ToList();

        Assert.True(unguarded.Count == 0, "Actions with no [Authorize] and no [AllowAnonymous]: " + string.Join(", ", unguarded));
    }

    /// <summary>
    /// The endpoints that need no sign-in. A new one must be added here on purpose, which makes opening an endpoint to the world a visible decision.
    /// </summary>
    private static readonly HashSet<string> AnonymousActions = new()
    {
        "AuthController.Login",
        "AuthController.PosLogin",
        "AuthController.RefreshToken",
        "CompanyController.LookupByCode",              // the login screen finds the company by its code
        "CompanySettingsController.GetBranding",       // logo and colours of the login screen
        "DeliveryWebhooksController.Bolt",             // delivery platforms call these; they are checked by their own secret
        "DeliveryWebhooksController.Delivery189",
        "DeliveryWebhooksController.Wolt",
        "DevicesController.Register",
        "LicensesController.Import",
        "LicensesController.ImportAllowed",             // says only whether this computer is the server
        "PublicMenuController.Get",                    // the QR menu a guest opens
        "StockRequestsController.ApproveFromMail",     // the links in the approval e-mail
        "StockRequestsController.RejectFromMail",
        "StockRequestsController.ConfirmApproveFromMail", // the button on the page those links open
        "StockRequestsController.ConfirmRejectFromMail",
        "SyncController.Pair",                         // a restaurant's server, by a one-time code
        "SyncController.Setup",                        // the installer, on the server computer, while it has no account
        "SyncController.IdBlocks",                     // the rest are checked by the server's own token
        "SyncController.License",
        "SyncController.Release",
        "SyncController.SecurityAlert",
        "SyncController.ReleasePackage",
        "SyncController.Snapshot",
        "SyncController.Upload",
    };

    [Fact]
    public void The_anonymous_endpoints_are_exactly_the_approved_ones()
    {
        var anonymous = AllActions()
            .Where(x => HasAnonymous(x.Controller) || HasAnonymous(x.Action))
            .Select(Name)
            .OrderBy(n => n)
            .ToList();

        Assert.Equal(AnonymousActions.OrderBy(n => n).ToList(), anonymous);
    }

    // ---- policies ----

    private static readonly HashSet<string> RegisteredPolicies = typeof(AppPermissions)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .Append(API.Extensions.AuthorizationExtensions.FileUploadPolicy)
        .Append(API.Extensions.AuthorizationExtensions.LineEditPolicy)
        .Append(API.Extensions.AuthorizationExtensions.LineRemovePolicy)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Every_policy_a_controller_names_is_registered()
    {
        var unknown = Controllers().SelectMany(c => c.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Select(a => (Member: c.Name, a.Policy)))
            .Concat(AllActions().SelectMany(x => x.Action.GetCustomAttributes<AuthorizeAttribute>().Select(a => (Member: Name(x), a.Policy))))
            .Where(x => !string.IsNullOrEmpty(x.Policy) && !RegisteredPolicies.Contains(x.Policy!))
            .Select(x => $"{x.Member} -> {x.Policy}")
            .ToList();

        Assert.True(unknown.Count == 0, "Policies that are not registered: " + string.Join(", ", unknown));
    }

    [Fact]
    public void Every_mutating_endpoint_asks_for_some_permission_not_just_a_sign_in()
    {
        // A bare [Authorize] only needs a valid login, so any user of any company role could change data through it.
        var bare = AllActions()
            .Where(x => x.Action.GetCustomAttributes().OfType<IActionHttpMethodProvider>()
                .SelectMany(p => p.HttpMethods).Any(m => m is "POST" or "PUT" or "PATCH" or "DELETE"))
            .Where(x => !HasAnonymous(x.Controller) && !HasAnonymous(x.Action))
            .Where(x => !PolicyOf(x).Any())
            .Where(x => !x.Action.GetCustomAttributes<AuthorizeAttribute>().Any(a => !string.IsNullOrEmpty(a.Roles)) && !x.Controller.GetCustomAttributes<AuthorizeAttribute>(true).Any(a => !string.IsNullOrEmpty(a.Roles)))
            .Select(Name)
            .OrderBy(n => n)
            .ToList();

        // Pinned: what is open to any signed-in user today. Shrinking this list is good; growing it must be a decision.
        Assert.Equal(BareMutations, bare);
    }

    private static IEnumerable<string> PolicyOf((Type Controller, MethodInfo Action) x) =>
        x.Action.GetCustomAttributes<AuthorizeAttribute>().Concat(x.Controller.GetCustomAttributes<AuthorizeAttribute>(true))
            .Select(a => a.Policy).Where(p => !string.IsNullOrEmpty(p))!;

    private static readonly List<string> BareMutations = new()
    {
        "NotificationsController.Delete",              // a user's own notifications
        "NotificationsController.MarkAllRead",
        "NotificationsController.MarkRead",
        "NotificationsController.MarkUnread",
        "OrdersController.Submit",
        "ProfileController.ChangePassword",            // a user's own password, with the current one
        "ProfileController.RemoveAvatar",              // a user's own profile
        "ProfileController.Update",
        "ProfileController.UploadAvatar",
        "ReservationsController.ChangeStatus",   // the handler asks for Confirm or Cancel by the action
        "SyncController.Connect",                      // the handler lets only the SuperAdmin
    };

    // ---- routes ----

    private static IEnumerable<(string Method, string Route, string Action)> RoutesOf(Type controller)
    {
        var controllerName = controller.Name.EndsWith("Controller") ? controller.Name[..^"Controller".Length] : controller.Name;
        var prefixes = controller.GetCustomAttributes<RouteAttribute>(inherit: true).Select(r => r.Template).DefaultIfEmpty("").ToList();

        foreach (var action in Actions(controller))
        {
            var methods = action.GetCustomAttributes().OfType<IActionHttpMethodProvider>().SelectMany(p => p.HttpMethods).Distinct().ToList();
            var templates = action.GetCustomAttributes().OfType<IRouteTemplateProvider>().Select(p => p.Template ?? "").DefaultIfEmpty("").ToList();
            foreach (var prefix in prefixes)
                foreach (var template in templates)
                    foreach (var method in methods)
                    {
                        var full = template.StartsWith('/') ? template.TrimStart('/') : $"{prefix}/{template}";
                        full = full.Replace("[controller]", controllerName, StringComparison.OrdinalIgnoreCase).Trim('/');
                        yield return (method, full.ToLowerInvariant(), $"{controller.Name}.{action.Name}");
                    }
        }
    }

    /// <summary>"orders/{id:int}" and "orders/{orderId}" are the same shape for matching: constraints and parameter names do not tell routes apart.</summary>
    private static string Shape(string route) =>
        string.Join('/', route.Split('/').Select(s => s.StartsWith('{') ? "{}" : s));

    [Fact]
    public void No_two_actions_answer_the_same_method_and_url()
    {
        var clashes = Controllers().SelectMany(RoutesOf)
            .GroupBy(r => (r.Method, Shape: Shape(r.Route)))
            .Where(g => g.Select(x => x.Action).Distinct().Count() > 1)
            .Select(g => $"{g.Key.Method} /{g.Key.Shape}: {string.Join(" vs ", g.Select(x => x.Action).Distinct())}")
            .ToList();

        Assert.True(clashes.Count == 0, "Ambiguous routes: " + string.Join("; ", clashes));
    }

    // ---- the paged endpoints ----

    [Theory]
    [InlineData(typeof(API.Controllers.StockMovementsController), "SearchPage", "GET", "api/stockmovements/paged", AppPermissions.WarehouseStockView)]
    [InlineData(typeof(API.Controllers.WarehouseStockController), "SearchPage", "GET", "api/warehousestock/search/paged", AppPermissions.WarehouseStockView)]
    [InlineData(typeof(FooderaERP.Api.Controllers.OrdersController), "GetPage", "GET", "api/orders/paged", AppPermissions.OrdersView)]
    [InlineData(typeof(API.Controllers.AuditLogsController), "GetPage", "GET", "api/auditlogs/paged", AppPermissions.AuditLogView)]
    public void A_paged_endpoint_has_its_route_and_asks_for_the_view_permission(Type controller, string action, string method, string route, string policy)
    {
        var info = controller.GetMethod(action)!;
        var authorize = info.GetCustomAttributes<AuthorizeAttribute>().Single();
        var routes = RoutesOf(controller).Where(r => r.Action == $"{controller.Name}.{action}").ToList();

        Assert.Equal(policy, authorize.Policy);
        Assert.Contains(routes, r => r.Method == method && r.Route == route);
    }
}
