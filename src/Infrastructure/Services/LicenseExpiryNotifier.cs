using Application.Common.Interfaces;
using Domain.Constants;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

/// <summary>
/// Hourly check of the licences (Online add-on, base subscription, Local key): 10, 5, 3, 2 and 1 days left and on expiry, the platform
/// SuperAdmins and the company's Admins get an in-app notification (once per stage).
/// </summary>
public class LicenseExpiryNotifier : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<LicenseExpiryNotifier> _logger;

    public LicenseExpiryNotifier(IServiceScopeFactory scopeFactory, ILogger<LicenseExpiryNotifier> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let the app finish starting (migrations, seeding) first.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Licence expiry check failed.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }

    /// <summary>Days before the end at which a reminder goes out; 0 is the expiry itself.</summary>
    private static readonly int[] Stages = [10, 5, 3, 2, 1, 0];

    private static int? StageFor(int daysLeft) =>
        daysLeft <= 0 ? 0 : Stages.Where(s => s > 0 && daysLeft <= s).Cast<int?>().LastOrDefault();

    private async Task CheckAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationService>();

        var now = DateTime.UtcNow;
        var soon = now.AddDays(Stages.Max());
        var licenses = await db.CompanyLicenses
            .Include(x => x.Company)
            .Where(x => (x.LicenseKeyExpiresAtUtc != null && x.LicenseKeyExpiresAtUtc <= soon)
                || (x.RemoteAccessEnabled && x.RemoteAccessExpiresAtUtc != null && x.RemoteAccessExpiresAtUtc <= soon)
                || (x.BaseExpiresAtUtc != null && x.BaseExpiresAtUtc <= soon))
            .ToListAsync(ct);

        if (licenses.Count == 0)
            return;

        var superAdmins = await UsersInRoleAsync(db, AppRoles.SuperAdmin, null, ct);

        foreach (var license in licenses)
        {
            var local = license.DeploymentType == Domain.Enums.DeploymentType.Local;
            if (local)
                await NotifyAsync(db, notifications, superAdmins, license, "Lisenziya açarının", license.LicenseKeyExpiresAtUtc,
                    license.LastExpiryNoticeDays, v => license.LastExpiryNoticeDays = v, now, expiredHint: "Sistemdən istifadəyə davam etmək üçün yeni açar daxil edin.", ct);
            else
            {
                if (license.RemoteAccessEnabled)
                    await NotifyAsync(db, notifications, superAdmins, license, "Online lisenziyanın", license.RemoteAccessExpiresAtUtc,
                        license.LastExpiryNoticeDays, v => license.LastExpiryNoticeDays = v, now,
                        expiredHint: "Sistemə yalnız qeydiyyatlı cihazlardan daxil olmaq mümkündür.", ct);
                await NotifyAsync(db, notifications, superAdmins, license, "Abunəliyin", license.BaseExpiresAtUtc,
                    license.LastBaseNoticeDays, v => license.LastBaseNoticeDays = v, now,
                    expiredHint: "Ödəniş edilənə qədər sistemdən istifadə dayandırılıb.", ct);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task NotifyAsync(
        AppDbContext db, INotificationService notifications, List<(int UserId, int CompanyId)> superAdmins,
        Domain.Entities.CompanyLicense license, string what, DateTime? expiresAt, int? lastStage, Action<int?> setStage,
        DateTime now, string expiredHint, CancellationToken ct)
    {
        if (expiresAt is not { } until)
            return;

        var daysLeft = (int)Math.Ceiling((until - now).TotalDays);
        if (StageFor(daysLeft) is not { } stage)
            return;

        // Already told for this stage (or a later one).
        if (lastStage is { } last && last <= stage)
            return;

        var companyName = license.Company?.Name ?? $"#{license.CompanyId}";
        var (title, companyMessage, adminMessage) = stage == 0
            ? ($"{what} vaxtı bitdi",
                $"{what} vaxtı bitdi. {expiredHint} Uzatmaq üçün bizimlə əlaqə saxlayın.",
                $"{companyName}: {what} vaxtı bitdi.")
            : ($"{what} bitməsinə {daysLeft} gün qalıb",
                $"{what} bitməsinə {daysLeft} gün qalıb. Kəsilməmək üçün ödənişi vaxtında edin.",
                $"{companyName}: {what} bitməsinə {daysLeft} gün qalıb.");

        foreach (var (userId, userCompanyId) in await UsersInRoleAsync(db, AppRoles.Admin, license.CompanyId, ct))
            await notifications.CreateAsync(userId, userCompanyId, title, companyMessage, "LicenseExpiry",
                license.Id, "CompanyLicense", cancellationToken: ct);

        foreach (var (userId, userCompanyId) in superAdmins)
            await notifications.CreateAsync(userId, userCompanyId, title, adminMessage, "LicenseExpiry",
                license.Id, "CompanyLicense", cancellationToken: ct);

        setStage(stage);
        _logger.LogInformation("Licence expiry notice sent. CompanyId: {CompanyId}, What: {What}, Stage: {Stage}", license.CompanyId, what, stage);
    }

    /// <summary>Active users holding a role by name — per-company roles share names, so scope by company.</summary>
    private static async Task<List<(int UserId, int CompanyId)>> UsersInRoleAsync(
        AppDbContext db, string roleName, int? companyId, CancellationToken ct)
    {
        var normalized = roleName.ToUpperInvariant();
        return (await (from ur in db.UserRoles
                       join r in db.Roles on ur.RoleId equals r.Id
                       join u in db.Users on ur.UserId equals u.Id
                       where r.NormalizedName == normalized && u.IsActive
                             && (companyId == null || (r.CompanyId == companyId && u.CompanyId == companyId))
                       select new { u.Id, u.CompanyId })
                .Distinct()
                .ToListAsync(ct))
            .Select(x => (x.Id, x.CompanyId))
            .ToList();
    }
}
