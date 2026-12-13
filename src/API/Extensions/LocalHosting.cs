using Microsoft.Extensions.Hosting.WindowsServices;

namespace API.Extensions;

public static class LocalHosting
{
    /// <summary>
    /// The usual builder, plus what a restaurant's own server needs. Windows starts a service in System32, so there the
    /// program's own folder is the content root; and the installation's settings lie in "config" next to the program folder,
    /// where an update does not overwrite them. Neither applies to development or the cloud.
    /// </summary>
    public static WebApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null
        });

        builder.Configuration.AddJsonFile(
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "config", "appsettings.Local.json")),
            optional: true,
            reloadOnChange: false);

        return builder;
    }
}
