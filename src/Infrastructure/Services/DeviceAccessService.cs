using System.Collections.Concurrent;
using Application.Common.Helpers;
using Domain.Entities;
using Application.Common.Interfaces;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

/// <summary>
/// Answers "may this request through?" for the Online/Offline gate. Runs on every authenticated
/// request, so licence state and device lookups are cached briefly and invalidated on change.
/// </summary>
public class DeviceAccessService : IDeviceAccessService
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LastSeenEvery = TimeSpan.FromMinutes(10);

    // Per-company version — bumping it makes every cached answer of that company stale at once.
    private static readonly ConcurrentDictionary<int, int> Versions = new();

    private readonly AppDbContext _context;
    private readonly IMemoryCache _cache;
    private readonly IDeploymentInfo _deployment;

    private readonly ILicenseKeyCheck _licenseKey;

    public DeviceAccessService(AppDbContext context, IMemoryCache cache, IDeploymentInfo deployment, ILicenseKeyCheck licenseKey)
    {
        _licenseKey = licenseKey;
        _context = context;
        _cache = cache;
        _deployment = deployment;
    }

    public async Task<AccessDecision> CheckAsync(int companyId, string? deviceKey, CancellationToken cancellationToken)
    {
        var version = Versions.GetOrAdd(companyId, 0);

        var archived = await _cache.GetOrCreateAsync($"arch:{companyId}:{version}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            return await _context.Companies.AsNoTracking().AnyAsync(x => x.Id == companyId && x.IsArchived, cancellationToken);
        });
        if (archived)
            return AccessDecision.CompanyArchived;

        // The base subscription (cloud companies; a Local installation is licensed by its key instead).
        if (!_deployment.IsLocal)
        {
            var baseExpired = await _cache.GetOrCreateAsync($"base:{companyId}:{version}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheFor;
                var until = await _context.CompanyLicenses.AsNoTracking()
                    .Where(x => x.CompanyId == companyId).Select(x => x.BaseExpiresAtUtc).FirstOrDefaultAsync(cancellationToken);
                return until is { } u && u <= DateTime.UtcNow;
            });
            if (baseExpired)
                return AccessDecision.SubscriptionExpired;
        }

        // A Local installation runs only while the company's licence key is valid, and only on computers
        // each registered with a monitor key of its own.
        if (_deployment.IsLocal)
        {
            var keyValid = await _cache.GetOrCreateAsync($"key:{companyId}:{version}", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheFor;
                var license = await _context.CompanyLicenses.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);
                return await _licenseKey.IsValidAsync(license, cancellationToken);
            });
            if (!keyValid)
                return AccessDecision.LicenseRequired;

            return await IsRegisteredAsync(companyId, deviceKey, version,
                    device => _licenseKey.IsMonitorValidAsync(device, cancellationToken), cancellationToken)
                ? AccessDecision.Allowed
                : AccessDecision.DeviceNotRegistered;
        }

        var remoteActive = await _cache.GetOrCreateAsync($"lic:{companyId}:{version}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            var license = await _context.CompanyLicenses.AsNoTracking()
                .FirstOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);
            return license?.IsRemoteAccessActive(DateTime.UtcNow) ?? false;
        });

        if (remoteActive)
            return AccessDecision.Allowed;

        return await IsRegisteredAsync(companyId, deviceKey, version, _ => Task.FromResult(true), cancellationToken)
            ? AccessDecision.Allowed
            : AccessDecision.DeviceNotRegistered;
    }

    private async Task<bool> IsRegisteredAsync(
        int companyId, string? deviceKey, int version, Func<TrustedDevice, Task<bool>> accepts, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(deviceKey))
            return false;

        var keyHash = SecretHash.Sha256Hex(deviceKey);
        return await _cache.GetOrCreateAsync($"dev:{companyId}:{version}:{keyHash}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            var device = await _context.TrustedDevices
                .FirstOrDefaultAsync(x => x.KeyHash == keyHash && x.IsActive && x.CompanyId == companyId, cancellationToken);
            if (device is null || !await accepts(device))
                return false;

            var now = DateTime.UtcNow;
            if (device.LastSeenAtUtc is null || now - device.LastSeenAtUtc > LastSeenEvery)
            {
                device.LastSeenAtUtc = now;
                await _context.SaveChangesAsync(cancellationToken);
            }
            return true;
        });
    }

    public void Invalidate(int companyId) => Versions.AddOrUpdate(companyId, 1, (_, v) => v + 1);
}
