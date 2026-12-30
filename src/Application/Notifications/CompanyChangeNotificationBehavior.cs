using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.CompanySettings.Commands.Update;
using Application.Restaurant.Commands.SetHeadOffice;
using Application.Restaurant.Commands.Update;
using MediatR;

namespace Application.Notifications;

/// <summary>
/// A company's own people changing its branches or its sign-in details is reported to the platform. In the cloud only: what a
/// restaurant's server changes while offline is reported when it is uploaded.
/// </summary>
public sealed class CompanyChangeNotificationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ICompanyChangeNotice _notice;
    private readonly ICurrentUserService _currentUser;
    private readonly IDeploymentInfo _deployment;

    public CompanyChangeNotificationBehavior(ICompanyChangeNotice notice, ICurrentUserService currentUser, IDeploymentInfo deployment)
    {
        _notice = notice;
        _currentUser = currentUser;
        _deployment = deployment;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not (UpdateRestaurantCommand or SetHeadOfficeCommand or UpdateCompanySettingsCommand)
            || _deployment.IsLocal || _currentUser.IsSuperAdmin)
            return await next();

        var companyId = _currentUser.CompanyId;
        var before = await _notice.ReadAsync(companyId, ct);
        var response = await next();
        await _notice.ReportAsync(companyId, before, ct);
        return response;
    }
}
