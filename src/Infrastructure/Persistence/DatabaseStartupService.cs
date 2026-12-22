using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Infrastructure.Identity;
using Infrastructure.Persistence.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Persistence;

/// <summary>
/// Brings the database up to date and fills in what every installation needs, before the server accepts requests.
/// A hosted service rather than a step before the start: a Windows service must report "running" within 30 seconds,
/// and the first migration of a restaurant's computer takes longer than that.
/// </summary>
public class DatabaseStartupService : IHostedService
{
    private readonly IServiceProvider _provider;
    private readonly ILogger<DatabaseStartupService> _logger;

    public DatabaseStartupService(IServiceProvider provider, ILogger<DatabaseStartupService> logger)
    {
        _provider = provider;
        _logger = logger;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _provider.CreateScope();

        var services = scope.ServiceProvider;

        var context = services.GetRequiredService<AppDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<AppRole>>();
        var userManager = services.GetRequiredService<UserManager<User>>();
        var identityAdminService = services.GetRequiredService<IIdentityAdminService>();
        var defaultsSeeder = services.GetRequiredService<ICompanyDefaultsSeeder>();
        var configuration = services.GetRequiredService<IConfiguration>();

        // Local installations bring their database up to date on their own — nobody runs
        // "dotnet ef database update" on a restaurant's computer.
        if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
            await context.Database.MigrateAsync();

        if (context.Database.IsRelational())
            await services.GetRequiredService<StoredSecretUpgrader>().UpgradeAsync(cancellationToken);

        // A paired server captures its changes; repeated here so that tables added by an update are covered too.
        var sync = services.GetRequiredService<ILocalSyncRepository>();
        if (services.GetRequiredService<IDeploymentInfo>().IsLocal && await sync.GetStateAsync(cancellationToken) is not null)
        {
            await sync.InstallChangeCaptureAsync(cancellationToken);
            // Its companies, roles and positions come from the cloud; making any here would take the cloud's ids.
            return;
        }

        var companyId = await CompanySeeder.SeedDefaultCompanyAsync(context);
        await IdentitySeeder.SeedRolesAndPermissionsAsync(roleManager, context);
        await AdminSeeder.SeedAdminAsync(userManager, context, configuration, companyId,
            required: !services.GetRequiredService<IDeploymentInfo>().IsLocal);

        // Every existing company must have its own role set (no-ops once already provisioned) —
        // covers companies created before per-tenant roles existed, and any created outside the
        // normal CreateCompany flow.
        // The platform's own company is no tenant: it gets no roles, defaults or positions.
        var allCompanyIds = await context.Companies
            .Where(c => c.CompanyCode != Domain.Constants.PlatformCompany.Code)
            .Select(c => c.Id).ToListAsync();
        foreach (var id in allCompanyIds)
        {
            await identityAdminService.CloneDefaultRolesForCompanyAsync(id);
            await defaultsSeeder.EnsureDefaultsAsync(id);

            // A role is the employee's job title: every role gets its position and every old position its role.
            // Never stops the start-up (the column may not exist yet when the migration is still pending).
            try
            {
                await identityAdminService.BackfillRolePositionsAsync(id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Role/position sync skipped for company {CompanyId}", id);
            }
        }
    }
}
