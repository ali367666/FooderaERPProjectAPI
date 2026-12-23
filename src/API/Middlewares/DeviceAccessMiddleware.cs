using System.Text.Json;
using Application.Common.Interfaces;
using Domain.Constants;

namespace API.Middlewares;

/// <summary>
/// Licence gate. A restaurant's own server, and a cloud company without an active Online licence, serve only
/// registered devices (X-Device-Key header); any other device gets 403 DEVICE_NOT_REGISTERED.
/// The SuperAdmin, anonymous endpoints and the licence/registration endpoints are never blocked. A company's
/// SuperAdmin account, which the platform team signs in with to help, needs no registration or licence key.
/// </summary>
public class DeviceAccessMiddleware
{
    public const string DeviceKeyHeader = "X-Device-Key";

    private static readonly string[] OpenPrefixes =
    [
        "/api/auth",
        "/api/licenses/me",
        "/api/licenses/import",
        "/api/devices/register",
        "/api/companies/lookup",
        "/api/company-settings/branding",
        "/api/public-menu",
        "/api/delivery-webhooks",
        "/swagger",
    ];

    private readonly RequestDelegate _next;

    public DeviceAccessMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ICurrentUserService currentUser, IDeviceAccessService access)
    {
        var path = context.Request.Path.Value ?? "";

        if (context.User.Identity?.IsAuthenticated == true
            && !currentUser.IsSuperAdmin
            && currentUser.CompanyId > 0
            && !context.Items.ContainsKey(BranchActingUserMiddleware.ActingItem)
            && !OpenPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            var deviceKey = context.Request.Headers[DeviceKeyHeader].ToString();
            var decision = await access.CheckAsync(currentUser.CompanyId, deviceKey, context.RequestAborted);
            var support = context.User.IsInRole(AppRoles.CompanySuperAdmin)
                && decision is AccessDecision.DeviceNotRegistered or AccessDecision.LicenseRequired
                    or AccessDecision.SubscriptionExpired;
            if (decision != AccessDecision.Allowed && !support)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(decision == AccessDecision.SubscriptionExpired
                    ? new
                    {
                        success = false,
                        code = "SUBSCRIPTION_EXPIRED",
                        message = "Sizin abunəlik bitib. Davam etmək üçün ödənişi edin və ya bizimlə əlaqə saxlayın."
                    }
                    : decision == AccessDecision.CompanyArchived
                    ? new
                    {
                        success = false,
                        code = "COMPANY_ARCHIVED",
                        message = "Bu şirkətin fəaliyyəti dayandırılıb. Platforma ilə əlaqə saxlayın."
                    }
                    : decision == AccessDecision.LicenseRequired
                    ? new
                    {
                        success = false,
                        code = "LICENSE_REQUIRED",
                        message = "Lisenziya açarı yoxdur və ya vaxtı bitib. Yeni açarı daxil edin."
                    }
                    : new
                    {
                        success = false,
                        code = "DEVICE_NOT_REGISTERED",
                        message = "Bu kompüter qeydiyyatdan keçməyib. Ona verilmiş açarı və ya kodu daxil edin."
                    }));
                return;
            }
        }

        await _next(context);
    }
}
