using Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Services;

/// <summary>
/// Setting "App:PublicApiUrl" wins (set it in production, behind a proxy the request host can be internal);
/// otherwise the address of the current request is used.
/// </summary>
public class PublicUrlProvider : IPublicUrlProvider
{
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public PublicUrlProvider(IConfiguration configuration, IHttpContextAccessor httpContextAccessor)
    {
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    public string ApiBaseUrl
    {
        get
        {
            var configured = _configuration["App:PublicApiUrl"];
            if (!string.IsNullOrWhiteSpace(configured))
                return configured.Trim().TrimEnd('/');

            var request = _httpContextAccessor.HttpContext?.Request;
            return request is null ? string.Empty : $"{request.Scheme}://{request.Host}".TrimEnd('/');
        }
    }
}
