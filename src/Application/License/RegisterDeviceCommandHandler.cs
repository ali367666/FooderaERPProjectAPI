using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.License;

/// <summary>
/// Anonymous: a computer trades its code for a permanent device key. In the cloud the code is a one-time code; on a
/// restaurant's own server it is that computer's signed monitor key, which is checked without internet.
/// </summary>
public class RegisterDeviceCommandHandler : IRequestHandler<RegisterDeviceCommand, RegisterDeviceResponse>
{
    private readonly ILicenseRepository _repo;
    private readonly IDeviceAccessService _access;

    private readonly IDeploymentInfo _deployment;
    private readonly ICompanyRepository _companies;
    private readonly ILicenseKeyService _keys;
    private readonly ILicenseKeyVault _vault;
    private readonly IRegistrationThrottle _throttle;
    private readonly ISecurityAlert _alert;
    private readonly IWorkstationRepository _workstations;

    public RegisterDeviceCommandHandler(ILicenseRepository repo, IDeviceAccessService access, IDeploymentInfo deployment,
        ICompanyRepository companies, ILicenseKeyService keys, ILicenseKeyVault vault, IRegistrationThrottle throttle, ISecurityAlert alert,
        IWorkstationRepository workstations)
    {
        _workstations = workstations;
        _throttle = throttle;
        _alert = alert;
        _deployment = deployment;
        _companies = companies;
        _keys = keys;
        _vault = vault;
        _repo = repo;
        _access = access;
    }

    public async Task<RegisterDeviceResponse> Handle(RegisterDeviceCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Request;
        var name = (dto.Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(name))
            throw new BadRequestException("Kodu və cihazın adını daxil edin.");

        if (name.Length > 100)
            name = name[..100];
        return await RegistrationAttempts.RunAsync(_throttle, _alert, request.IpAddress, () => _deployment.IsLocal
            ? RegisterMonitorAsync(dto.Code, name, cancellationToken)
            : RegisterWithCodeAsync(dto.Code, name, cancellationToken), cancellationToken);
    }

    private async Task<RegisterDeviceResponse> RegisterWithCodeAsync(string submitted, string name, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var code = await _repo.GetUsableRegistrationCodeAsync(
            SecretHash.Sha256Hex(SecretHash.NormalizeCode(submitted)), now, cancellationToken)
            ?? throw new BadRequestException("Kod yanlışdır, istifadə olunub və ya vaxtı bitib.");

        var key = SecretHash.NewDeviceKey();
        var device = new TrustedDevice
        {
            CompanyId = code.CompanyId,
            Name = name,
            KeyHash = SecretHash.Sha256Hex(key),
            IsActive = true,
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        };

        await _repo.AddDeviceAsync(device, cancellationToken);
        code.UsedAtUtc = now;
        await _repo.SaveChangesAsync(cancellationToken);

        code.UsedByDeviceId = device.Id;
        await _repo.SaveChangesAsync(cancellationToken);
        _access.Invalidate(code.CompanyId);

        return new RegisterDeviceResponse { DeviceKey = key, DeviceName = device.Name, CompanyId = device.CompanyId };
    }

    private async Task<RegisterDeviceResponse> RegisterMonitorAsync(string raw, string name, CancellationToken cancellationToken)
    {
        var monitorKey = string.Concat(raw.Where(c => !char.IsWhiteSpace(c)));
        var payload = _keys.VerifyMonitor(monitorKey)
            ?? throw new BadRequestException("Monitor açarı yanlışdır və ya zədələnib.");
        if (payload.RedeemByUtc <= DateTime.UtcNow)
            throw new BadRequestException("Açarın daxil edilmə vaxtı (30 dəqiqə) bitib. Yeni açar istəyin.");
        var company = await _companies.GetByCompanyCodeAsync(payload.CompanyCode, cancellationToken)
            ?? throw new BadRequestException($"Bu açar '{payload.CompanyCode}' şirkət kodu üçündür — bu quraşdırmada belə şirkət yoxdur.");
        if (await _repo.IsMonitorKeyUsedAsync(payload.KeyId, cancellationToken))
            throw new BadRequestException("Bu açar artıq istifadə olunub. Hər kompüter üçün ayrıca açar lazımdır.");

        var now = DateTime.UtcNow;
        var deviceKey = SecretHash.NewDeviceKey();
        var device = new TrustedDevice
        {
            CompanyId = company.Id,
            // A key made for a POS terminal names the computer itself; what was typed does not count.
            Name = payload.MonitorName ?? name,
            KeyHash = SecretHash.Sha256Hex(deviceKey),
            MonitorKeyId = payload.KeyId,
            ProtectedMonitorKey = _vault.Protect(monitorKey),
            IsActive = true,
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        };

        await _repo.AddDeviceAsync(device, cancellationToken);
        await _repo.SaveChangesAsync(cancellationToken);
        _access.Invalidate(company.Id);

        var terminal = payload.MonitorName is null
            ? null
            : (await _workstations.GetAllByCompanyAsync(company.Id, null, cancellationToken)).FirstOrDefault(x => x.IsActive
                && string.Equals(x.Name, payload.MonitorName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.Restaurant?.Name, payload.BranchName, StringComparison.OrdinalIgnoreCase));

        return new RegisterDeviceResponse
        {
            DeviceKey = deviceKey,
            DeviceName = device.Name,
            CompanyId = company.Id,
            WorkstationId = terminal?.Id,
            WorkstationName = terminal?.Name,
            RestaurantId = terminal?.RestaurantId,
            RestaurantName = terminal?.Restaurant?.Name,
        };
    }
}
