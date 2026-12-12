using Application.Common.Caching;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using MediatR;

namespace Application.Common.Behaviors;

/// <summary>
/// Reuses the answer of an <see cref="ICachedQuery"/>. It sits last in the pipeline, so validation and the ownership checks have
/// already run. The key carries the company of the caller and the version of the tags the answer depends on.
/// </summary>
public class CachingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : class
{
    private readonly IQueryCache _cache;
    private readonly ICurrentUserService _currentUser;

    public CachingBehavior(IQueryCache cache, ICurrentUserService currentUser)
    {
        _cache = cache;
        _currentUser = currentUser;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not ICachedQuery cached)
            return await next();

        if (_currentUser.IsSuperAdmin && cached.CacheOnlyWithCompany && cached.CacheCompanyId is not > 0)
            return await next();

        var companyId = _currentUser.IsSuperAdmin && cached.CacheCompanyId is > 0 ? cached.CacheCompanyId.Value : _currentUser.CompanyId;
        var tags = cached.CacheTags.Append(CacheTag.CompanyWide).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();

        var version = await _cache.GetVersionAsync(companyId, tags, cancellationToken);
        if (version is null)
            return await next();

        var key = $"q:{companyId}:{typeof(TRequest).Name}:{cached.CacheKey}:{version}";

        var hit = await _cache.GetAsync<TResponse>(key, cancellationToken);
        if (hit is not null)
            return hit;

        var response = await next();
        await _cache.SetAsync(key, response, cached.CacheDuration, cancellationToken);
        return response;
    }
}
