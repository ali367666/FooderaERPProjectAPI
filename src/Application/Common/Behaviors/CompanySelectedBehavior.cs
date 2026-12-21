using System.Collections.Concurrent;
using System.Reflection;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Common.Behaviors;

/// <summary>
/// The platform SuperAdmin acts on the company they picked in the dashboard (the X-Company-Id header), or on their own company
/// when they picked none. A command that points at a branch of ANOTHER company would still succeed (the branch decides the
/// company), but everything read back is looked up under the company they act on, so the new record would never show up.
/// Such a command is refused until that company is picked — unless the request itself carries the company (the employee
/// form's company picker).
/// </summary>
public class CompanySelectedBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly ConcurrentDictionary<Type, Func<object, (int RestaurantId, int CompanyId)>> Readers = new();

    private readonly ICurrentUserService _currentUserService;
    private readonly IRestaurantRepository _restaurantRepository;

    public CompanySelectedBehavior(ICurrentUserService currentUserService, IRestaurantRepository restaurantRepository)
    {
        _currentUserService = currentUserService;
        _restaurantRepository = restaurantRepository;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (_currentUserService.IsSuperAdmin && typeof(TRequest).Name.EndsWith("Command", StringComparison.Ordinal))
        {
            var (restaurantId, companyId) = Readers.GetOrAdd(typeof(TRequest), BuildReader).Invoke(request);
            if (restaurantId > 0 && companyId <= 0)
            {
                var restaurant = await _restaurantRepository.GetByIdAsync(restaurantId, cancellationToken);
                if (restaurant is not null && restaurant.CompanyId != _currentUserService.CompanyId)
                    throw new BadRequestException("Əvvəlcə şirkəti seçin.");
            }
        }

        return await next();
    }

    /// <summary>Reads the branch and the company the request names (on the request or on its Request DTO); 0 when absent.</summary>
    private static Func<object, (int, int)> BuildReader(Type requestType)
    {
        var dtoProp = requestType.GetProperty("Request", BindingFlags.Public | BindingFlags.Instance);
        var holders = new List<(PropertyInfo? Via, Type Type)> { (null, requestType) };
        if (dtoProp is not null)
            holders.Add((dtoProp, dtoProp.PropertyType));

        int Read(object request, string name)
        {
            foreach (var (via, type) in holders)
            {
                var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (prop is null || (prop.PropertyType != typeof(int) && prop.PropertyType != typeof(int?)))
                    continue;
                var target = via is null ? request : via.GetValue(request);
                if (target is not null && prop.GetValue(target) is int value)
                    return value;
            }

            return 0;
        }

        return request => (Read(request, "RestaurantId"), Read(request, "CompanyId"));
    }
}
