using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace API.Extensions;

public static class ForwardedHeadersExtensions
{
    /// <summary>
    /// With a reverse proxy in front every request seems to come from the proxy, so the limits and the locks
    /// on wrong codes would count everyone together. Setting ForwardedHeaders:KnownProxies (the proxy's
    /// addresses) makes the server read the real address from the proxy's header, and only from those proxies.
    /// </summary>
    public static WebApplication UseConfiguredForwardedHeaders(this WebApplication app)
    {
        var proxies = app.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>();
        if (proxies is not { Length: > 0 })
            return app;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1,
        };
        options.KnownProxies.Clear();
        options.KnownNetworks.Clear();
        foreach (var proxy in proxies)
            if (IPAddress.TryParse(proxy, out var address))
                options.KnownProxies.Add(address);

        app.UseForwardedHeaders(options);
        return app;
    }
}
