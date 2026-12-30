using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.License;

// ---------------------------------------------------------------- Handlers

internal static class LicenseMapping
{
    public static void Fill(LicenseStatusResponse r, CompanyLicense? l, int companyId, DateTime now)
    {
        r.CompanyId = companyId;
        r.DeploymentType = (l?.DeploymentType ?? DeploymentType.Cloud).ToString();
        r.RemoteAccessEnabled = l?.RemoteAccessEnabled ?? false;
        r.RemoteAccessActive = l?.IsRemoteAccessActive(now) ?? false;
        r.RemoteAccessExpiresAtUtc = l?.RemoteAccessExpiresAtUtc;
        r.OfflineModeEnabled = l?.OfflineModeEnabled ?? false;
        r.LicenseKeyExpiresAtUtc = l?.LicenseKeyExpiresAtUtc;
        r.LicenseKeyValid = l?.IsLicenseKeyValid(now) ?? false;
        r.BaseExpiresAtUtc = l?.BaseExpiresAtUtc;
        r.BaseExpired = l?.IsBaseExpired(now) ?? false;
        r.BaseDaysLeft = l?.BaseExpiresAtUtc is { } baseUntil ? Math.Max(0, (int)Math.Ceiling((baseUntil - now).TotalDays)) : null;

        // Days left of whatever the company is counting down to (key on Local, Online in the cloud).
        var until = l?.DeploymentType == DeploymentType.Local ? l.LicenseKeyExpiresAtUtc : l?.RemoteAccessExpiresAtUtc;
        r.DaysLeft = until is { } u ? Math.Max(0, (int)Math.Ceiling((u - now).TotalDays)) : null;
    }

    public static async Task<CompanyLicenseDetailResponse> DetailAsync(
        ILicenseRepository repo, int companyId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var license = await repo.GetByCompanyIdAsync(companyId, ct);
        var response = new CompanyLicenseDetailResponse { MonthlyPrice = license?.MonthlyPrice, BaseMonthlyPrice = license?.BaseMonthlyPrice };
        Fill(response, license, companyId, now);

        response.Payments = (await repo.GetPaymentsAsync(companyId, ct)).Select(p => new LicensePaymentResponse
        {
            Id = p.Id,
            Months = p.Months,
            Amount = p.Amount,
            PeriodFromUtc = p.PeriodFromUtc,
            PeriodToUtc = p.PeriodToUtc,
            Note = p.Note,
            Kind = p.Kind.ToString(),
            CreatedByUserName = p.CreatedByUser?.FullName,
            CreatedAtUtc = p.CreatedAtUtc
        }).ToList();

        // Payments come newest first. A licence given by setting its date has none: its record is as old as the licence.
        response.IssuedAtUtc = response.Payments.LastOrDefault()?.CreatedAtUtc
            ?? (license is { RemoteAccessExpiresAtUtc: not null } or { BaseExpiresAtUtc: not null } or { LicenseKeyExpiresAtUtc: not null }
                ? license.CreatedAtUtc
                : null);

        response.Devices = (await repo.GetDevicesAsync(companyId, ct)).Select(d => new TrustedDeviceResponse
        {
            Id = d.Id,
            Name = d.Name,
            IsActive = d.IsActive,
            CreatedAtUtc = d.CreatedAtUtc,
            LastSeenAtUtc = d.LastSeenAtUtc
        }).ToList();

        return response;
    }

    public static void EnsureSuperAdmin(ICurrentUserService currentUser)
    {
        if (!currentUser.IsSuperAdmin)
            throw new BadRequestException("Lisenziyanı yalnız platforma administratoru idarə edə bilər.");
    }
}
