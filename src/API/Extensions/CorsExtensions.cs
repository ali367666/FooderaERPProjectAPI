namespace API.Extensions;

public static class CorsExtensions
{
    public const string FrontendPolicy = "AllowFrontend";

    public static IServiceCollection AddFrontendCors(
        this IServiceCollection services,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        services.AddCors(options =>
        {
            options.AddPolicy(FrontendPolicy, policy =>
            {
                var isLocalInstallation = string.Equals(configuration["Deployment:Mode"], "Local", StringComparison.OrdinalIgnoreCase);
                if (environment.IsDevelopment() || isLocalInstallation)
                {
                    // Dev, and a restaurant's Local installation (reachable only inside its own network):
                    // terminals open the app via the server's LAN IP, which isn't known in advance.
                    policy.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod();
                }
                else
                {
                    var origins = configuration.GetSection("Cors:Origins").Get<string[]>() is { Length: > 0 } configured
                        ? configured
                        : new[] { "http://localhost:3000" };
                    policy
                        .WithOrigins(origins)
                        .AllowAnyHeader()
                        .AllowAnyMethod();
                }
            });
        });

        return services;
    }
}
