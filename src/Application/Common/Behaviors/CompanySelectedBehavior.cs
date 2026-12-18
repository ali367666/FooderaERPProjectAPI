using System.Collections.Concurrent;
using System.Reflection;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using MediatR;

namespace Application.Common.Behaviors;

/// <summary>
/// The platform SuperAdmin in the all-companies view has no company of their own. A command that points at a branch or a
/// table would still succeed (the branch decides the company), but everything read back is looked up under the caller's
/// company, so the new record would never show up. Such a command is refused until a company is picked — unless the
/// request itself carries the company (the employee form's company picker).
/// </summary>
public class CompanySelectedBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, Func<object, bool>> Checks = new();

    private readonly ICurrentUserService _currentUserService;

    public CompanySelectedBehavior(ICurrentUserService currentUserService) => _currentUserService = currentUserService;

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (_currentUserService.IsSuperAdmin
            && _currentUserService.CompanyId <= 0
            && typeof(TRequest).Name.EndsWith("Command", StringComparison.Ordinal)
            && Checks.GetOrAdd(typeof(TRequest), BuildCheck).Invoke(request))
        {
            throw new BadRequestException("Əvvəlcə şirkəti seçin.");
        }

        return next();
    }

    /// <summary>True when the request names a branch or a table and no company.</summary>
    private static Func<object, bool> BuildCheck(Type requestType)
    {
        var dtoProp = requestType.GetProperty("Request", BindingFlags.Public | BindingFlags.Instance);
        var holders = new List<(PropertyInfo? Via, Type Type)> { (null, requestType) };
        if (dtoProp is not null)
            holders.Add((dtoProp, dtoProp.PropertyType));

        PropertyInfo? Find(Type t, string name) => t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);

        int Read(object request, string name)
        {
            foreach (var (via, type) in holders)
            {
                var prop = Find(type, name);
                if (prop is null || (prop.PropertyType != typeof(int) && prop.PropertyType != typeof(int?)))
                    continue;
                var target = via is null ? request : via.GetValue(request);
                if (target is not null && prop.GetValue(target) is int value)
                    return value;
            }

            return 0;
        }

        return request => (Read(request, "RestaurantId") > 0 || Read(request, "TableId") > 0) && Read(request, "CompanyId") <= 0;
    }
}
