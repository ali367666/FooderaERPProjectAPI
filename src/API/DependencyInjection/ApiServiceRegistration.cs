using API.Authorization;
using API.Extensions;
using Application.StoreMode.Notifications;
using Microsoft.AspNetCore.Authorization;

namespace API.DependencyInjection;

public static class ApiServiceRegistration
{
    public static IServiceCollection AddApiServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        services.AddControllers();
        services.AddMailDataProtection(configuration);

        services.AddEndpointsApiExplorer();
        services.AddJwtSwagger();

        services.AddJwtAuthentication(configuration);
        services.AddPermissionPolicies();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, PermissionResultHandler>();

        services.AddSignalR();
        services.AddSingleton<IStoreRealtime, SignalRStoreRealtime>();

        services.AddFrontendCors(configuration, environment);

        return services;
    }
}
