using API.Authorization;
using API.Extensions;
using API.Serialization;
using Application.StoreMode.Notifications;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.DependencyInjection;

public static class ApiServiceRegistration
{
    public static IServiceCollection AddApiServices(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        // Does nothing unless the program was started by Windows as a service (a restaurant's own server).
        services.AddWindowsService();
        services.AddControllers(options => options.Filters.Add<API.Filters.CloudOwnedDataFilter>());
        services.AddApiRateLimiting();
        services.AddOptions<JsonOptions>()
            .Configure<FileAddress>((options, address) => options.JsonSerializerOptions.Converters.Add(new FileUrlJsonConverter(address)));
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
