using Microsoft.AspNetCore.DataProtection;

namespace API.Extensions;

public static class DataProtectionExtensions
{
    /// <summary>
    /// Encrypts the companies' mail passwords. The keys must survive restarts and updates: a container gets a folder on
    /// a volume (DataProtection:KeysPath); without it they are kept in the user profile of the computer.
    /// </summary>
    public static IServiceCollection AddMailDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        var dataProtection = services.AddDataProtection().SetApplicationName("FooderaERP");
        if (configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));

        return services;
    }
}
