using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Services;

/// <summary>
/// Where browsers reach the stored files. "Minio:PublicEndpoint" is either a fixed address (a domain) or has "{host}" in it,
/// which stands for the address the browser used to reach the API: a server whose IP changes needs no new setting.
/// </summary>
public class FileAddress
{
    private const string HostToken = "{host}";

    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public FileAddress(IConfiguration configuration, IHttpContextAccessor httpContextAccessor)
    {
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>The address to save for a newly uploaded file.</summary>
    public string For(string objectName)
    {
        if (BrowsedSecurely() is { } origin)
            return $"{origin}/{_configuration["Minio:Bucket"]}/{objectName}";

        var endpoint = PublicEndpoint() is { } publicEndpoint
            ? publicEndpoint.Replace(HostToken, BrowsedHost() ?? "localhost")
            : _configuration["Minio:Endpoint"]!;
        return $"{Scheme()}://{endpoint}/{_configuration["Minio:Bucket"]}/{objectName}";
    }

    /// <summary>
    /// A stored file's address as it is reachable now. Anything else (plain text, a link to another site) comes back
    /// unchanged, and so does a stored address when there is nothing better to put in its place.
    /// </summary>
    public string Current(string value)
    {
        // Runs for every text of every response, so everything that is not a link leaves at once.
        if (!value.StartsWith("http://", StringComparison.Ordinal) && !value.StartsWith("https://", StringComparison.Ordinal))
            return value;

        var path = value.IndexOf('/', value.IndexOf("://", StringComparison.Ordinal) + 3);
        if (path < 0 || !value.AsSpan(path).StartsWith($"/{_configuration["Minio:Bucket"]}/"))
            return value;

        if (PublicEndpoint() is not { } endpoint)
            return value;

        if (endpoint.Contains(HostToken))
        {
            if (BrowsedSecurely() is { } origin)
                return $"{origin}{value[path..]}";

            if (BrowsedHost() is not { } host)
                return value;
            endpoint = endpoint.Replace(HostToken, host);
        }

        return $"{Scheme()}://{endpoint}{value[path..]}";
    }

    /// <summary>
    /// The address a browser came in on over https, on a server that keeps the files on its own disk and has no fixed
    /// address for them ("{host}"): the https proxy serves them beside the app, and a secure page may not load them over
    /// http. With a separate file store (MinIO) the API's own address serves no files, so it is not used.
    /// </summary>
    private string? BrowsedSecurely() =>
        _httpContextAccessor.HttpContext?.Request is { IsHttps: true, Host.HasValue: true } request
        && PublicEndpoint()?.Contains(HostToken) == true
        && !string.IsNullOrWhiteSpace(_configuration["Files:LocalPath"])
            ? $"https://{request.Host.Value}"
            : null;

    private string? PublicEndpoint() =>
        _configuration["Minio:PublicEndpoint"] is { Length: > 0 } endpoint ? endpoint : null;

    private string? BrowsedHost() =>
        _httpContextAccessor.HttpContext?.Request.Host.Host is { Length: > 0 } host ? host : null;

    private string Scheme() =>
        bool.TryParse(_configuration["Minio:UseSSL"], out var ssl) && ssl ? "https" : "http";
}
