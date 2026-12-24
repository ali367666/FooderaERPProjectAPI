using Domain.Constants;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace API.Extensions;

public static class AuthorizationExtensions
{
    /// <summary>Image upload: whoever may edit a menu item, a menu category, the company settings or the company itself.</summary>
    public const string FileUploadPolicy = "FileUpload";

    /// <summary>Changing a line: what is not confirmed yet may be corrected by whoever adds products; the handler guards the rest.</summary>
    public const string LineEditPolicy = "OrderLineEdit";

    /// <summary>Removing a line: as <see cref="LineEditPolicy"/>.</summary>
    public const string LineRemovePolicy = "OrderLineRemove";

    private static readonly string[] FileUploadPermissions =
    {
        AppPermissions.MenuItemUpdate, AppPermissions.MenuCategoryUpdate,
        AppPermissions.CompanySettingsUpdate, AppPermissions.CompanyUpdate,
    };

    public static IServiceCollection AddPermissionPolicies(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            var permissionValues = typeof(AppPermissions)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(x => x.IsLiteral && !x.IsInitOnly && x.FieldType == typeof(string))
                .Select(x => (string)x.GetRawConstantValue()!)
                .Distinct(StringComparer.OrdinalIgnoreCase);

            foreach (var permission in permissionValues)
            {
                options.AddPolicy(permission, policy => policy.RequireClaim("Permission", permission));
            }

            options.AddPolicy(LineEditPolicy, policy => policy.RequireAssertion(context =>
                context.User.HasClaim("Permission", AppPermissions.PosEditProductInSale)
                || context.User.HasClaim("Permission", AppPermissions.OrdersAdd)));
            options.AddPolicy(LineRemovePolicy, policy => policy.RequireAssertion(context =>
                context.User.HasClaim("Permission", AppPermissions.PosDeleteProductInSale)
                || context.User.HasClaim("Permission", AppPermissions.OrdersAdd)));
            options.AddPolicy(FileUploadPolicy, policy => policy.RequireAssertion(context =>
                context.User.Claims.Any(c => c.Type == "Permission" && FileUploadPermissions.Contains(c.Value))));
        });

        return services;
    }
}