using DeviceAgent.Bridges;
using DeviceAgent.Options;
using DeviceAgent.Printing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DeviceAgent.DependencyInjection;

public static class AgentServiceRegistration
{
    public static IServiceCollection AddDeviceAgent(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddWindowsService();
        services.Configure<AgentOptions>(configuration.GetSection("Agent"));
        services.AddSingleton<RawPrinter>();
        services.AddSingleton<PrinterBridge>();
        services.AddSingleton<SerialBridge>();
        services.AddHostedService<BridgeHostService>();
        return services;
    }
}
