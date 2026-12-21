using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Sync.Dtos.Request;
using Domain.Constants;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

/// <summary>Notifies the SuperAdmins of this server; a paired restaurant server also tells the cloud.</summary>
public class SecurityAlert : ISecurityAlert
{
    public const string NotificationType = "SecurityAlert";

    private readonly AppDbContext _context;
    private readonly INotificationService _notifications;
    private readonly ILocalSyncRepository _sync;
    private readonly ICloudSyncClient _cloud;
    private readonly IDeploymentInfo _deployment;
    private readonly ILogger<SecurityAlert> _logger;

    public SecurityAlert(AppDbContext context, INotificationService notifications, ILocalSyncRepository sync,
        ICloudSyncClient cloud, IDeploymentInfo deployment, ILogger<SecurityAlert> logger)
    {
        _context = context;
        _notifications = notifications;
        _sync = sync;
        _cloud = cloud;
        _deployment = deployment;
        _logger = logger;
    }

    public async Task ReportAsync(string what, string? ipAddress, CancellationToken cancellationToken)
    {
        _logger.LogWarning("Security notice. What: {What}, Ip: {Ip}", what, ipAddress);
        try
        {
            var superAdmins = await (from ur in _context.UserRoles
                                     join r in _context.Roles on ur.RoleId equals r.Id
                                     join u in _context.Users on ur.UserId equals u.Id
                                     where r.NormalizedName == AppRoles.SuperAdmin.ToUpper() && u.IsActive
                                     select new { u.Id, u.CompanyId })
                .Distinct()
                .ToListAsync(cancellationToken);
            foreach (var admin in superAdmins)
                await _notifications.CreateAsync(admin.Id, admin.CompanyId, "Səhv giriş cəhdləri",
                    $"{what}. Ünvan: {ipAddress ?? "naməlum"}.",
                    NotificationType, cancellationToken: cancellationToken);

            if (_deployment.IsLocal && await _sync.GetStateAsync(cancellationToken) is { } state)
                await _cloud.SendSecurityAlertAsync(state.CloudUrl, _sync.ReadToken(state),
                    new SecurityAlertRequest { What = what, IpAddress = ipAddress }, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "The notice about a locked computer could not be delivered.");
        }
    }
}
