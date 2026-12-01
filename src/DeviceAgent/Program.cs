using DeviceAgent.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    // The settings file lies beside the program, wherever it is started from.
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddDeviceAgent(builder.Configuration);

builder.Build().Run();
