using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.License;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

using Infrastructure.Services;
using Microsoft.Extensions.Caching.Memory;
using Application.Common.Interfaces.Abstracts.Services;
namespace Tests;

/// <summary>
/// The licence handlers decide who may use the system and from which devices. Real repository on the InMemory database; the key signer,
/// the deployment mode and the device cache are replaced so each rule can be driven on its own.
/// </summary>
public class LicenseHandlerTests
{
    private static readonly DateTime Soon = DateTime.UtcNow.AddDays(30);

    private readonly AppDbContext _db = new InMemoryAppDbContext(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly ILicenseRepository _repo;
    private readonly ICompanyRepository _companies = Substitute.For<ICompanyRepository>();
    private readonly ILicenseKeyService _keys = Substitute.For<ILicenseKeyService>();
    private readonly IDeploymentInfo _deployment = Substitute.For<IDeploymentInfo>();
    private readonly IDeviceAccessService _access = Substitute.For<IDeviceAccessService>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public LicenseHandlerTests()
    {
        _repo = new LicenseRepository(_db);
        _user.IsSuperAdmin.Returns(true);
        _user.UserId.Returns(9);
        AddCompany(1, "ACME");
        AddCompany(2, "BETA");
    }

    private void AddCompany(int id, string code)
    {
        var company = new Company { Id = id, CompanyCode = code, Name = $"Şirkət {code}", CountryCode = "AZ" };
        _db.Companies.Add(company);
        _db.SaveChanges();
        _companies.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(company);
        _companies.GetByCompanyCodeAsync(code, Arg.Any<CancellationToken>()).Returns(company);
    }

    // ---- registration codes and devices ----

    private async Task<string> NewCode(int companyId = 1) =>
        (await new CreateDeviceRegistrationCodeCommandHandler(_repo, _user)
            .Handle(new CreateDeviceRegistrationCodeCommand(companyId), default)).Code;

    private Task<RegisterDeviceResponse> Register(string code, string name = "Kassa 1") =>
        new RegisterDeviceCommandHandler(_repo, _access, _deployment, _companies, _keys, new PlainLicenseKeyVault(),
            new RegistrationThrottle(new MemoryCache(new MemoryCacheOptions())), Substitute.For<ISecurityAlert>(),
            Substitute.For<IWorkstationRepository>())
            .Handle(new RegisterDeviceCommand(new RegisterDeviceRequest { Code = code, Name = name }), default);

    [Fact]
    public async Task A_registration_code_is_stored_only_as_a_hash_and_lasts_a_day()
    {
        var code = await NewCode();

        var stored = _db.DeviceRegistrationCodes.Single();
        Assert.NotEqual(code, stored.CodeHash);
        Assert.Equal(SecretHash.Sha256Hex(SecretHash.NormalizeCode(code)), stored.CodeHash);
        Assert.InRange((stored.ExpiresAtUtc - DateTime.UtcNow).TotalHours, 23.9, 24.1);
        Assert.Matches("^[A-Z0-9]{4}-[A-Z0-9]{4}$", code);
    }

    [Fact]
    public async Task Only_the_platform_administrator_may_make_codes_issue_keys_change_licences_or_revoke_devices()
    {
        _user.IsSuperAdmin.Returns(false);

        await Assert.ThrowsAsync<BadRequestException>(() => NewCode());
        await Assert.ThrowsAsync<BadRequestException>(() => new IssueLicenseKeyCommandHandler(_repo, _companies, _keys, _user, new PlainLicenseKeyVault()).Handle(new IssueLicenseKeyCommand(1), default));
        await Assert.ThrowsAsync<BadRequestException>(() => new UpdateCompanyLicenseCommandHandler(_repo, _user, _access)
            .Handle(new UpdateCompanyLicenseCommand(1, new UpdateCompanyLicenseRequest()), default));
        await Assert.ThrowsAsync<BadRequestException>(() => new RevokeTrustedDeviceCommandHandler(_repo, _user, _access).Handle(new RevokeTrustedDeviceCommand(1), default));
    }

    [Fact]
    public async Task A_device_trades_the_code_for_a_key_and_only_the_keys_hash_is_kept()
    {
        var code = await NewCode(2);

        var response = await Register(code, "  Bar kassası  ");

        var device = _db.TrustedDevices.Single();
        Assert.Equal(2, response.CompanyId);
        Assert.Equal("Bar kassası", device.Name);
        Assert.True(device.IsActive);
        Assert.NotEqual(response.DeviceKey, device.KeyHash);
        Assert.Equal(SecretHash.Sha256Hex(response.DeviceKey), device.KeyHash);
        _access.Received(1).Invalidate(2);
    }

    [Fact]
    public async Task The_code_works_without_the_dash_and_in_any_case_but_only_once()
    {
        var code = await NewCode();

        await Register(code.Replace("-", "").ToLowerInvariant());

        var used = _db.DeviceRegistrationCodes.Single();
        Assert.NotNull(used.UsedAtUtc);
        Assert.Equal(_db.TrustedDevices.Single().Id, used.UsedByDeviceId);
        await Assert.ThrowsAsync<BadRequestException>(() => Register(code));
        Assert.Single(_db.TrustedDevices);
    }

    [Fact]
    public async Task An_expired_or_unknown_code_registers_nothing()
    {
        var code = await NewCode();
        _db.DeviceRegistrationCodes.Single().ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
        _db.SaveChanges();

        await Assert.ThrowsAsync<BadRequestException>(() => Register(code));
        await Assert.ThrowsAsync<BadRequestException>(() => Register("ZZZZ-ZZZZ"));
        Assert.Empty(_db.TrustedDevices);
    }

    [Theory]
    [InlineData("", "Kassa")]
    [InlineData("ABCD-EFGH", "   ")]
    public async Task A_code_and_a_name_are_both_required(string code, string name)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Register(code, name));
    }

    [Fact]
    public async Task A_very_long_device_name_is_cut_to_a_hundred_characters()
    {
        var code = await NewCode();

        await Register(code, new string('k', 300));

        Assert.Equal(100, _db.TrustedDevices.Single().Name.Length);
    }

    [Fact]
    public async Task Revoking_a_device_switches_it_off_stamps_who_did_it_and_clears_the_cache()
    {
        _db.TrustedDevices.Add(new TrustedDevice { Id = 5, CompanyId = 2, Name = "d", KeyHash = "h", IsActive = true });
        _db.SaveChanges();

        await new RevokeTrustedDeviceCommandHandler(_repo, _user, _access).Handle(new RevokeTrustedDeviceCommand(5), default);

        var device = _db.TrustedDevices.Single();
        Assert.False(device.IsActive);
        Assert.Equal(9, device.LastModifiedByUserId);
        _access.Received(1).Invalidate(2);
        Assert.Null(await _repo.GetActiveDeviceByKeyHashAsync("h", default));
    }

    [Fact]
    public async Task Revoking_a_device_that_does_not_exist_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => new RevokeTrustedDeviceCommandHandler(_repo, _user, _access).Handle(new RevokeTrustedDeviceCommand(99), default));
    }

    // ---- changing a company's licence ----

    private Task<CompanyLicenseDetailResponse> Update(UpdateCompanyLicenseRequest request, int companyId = 1) =>
        new UpdateCompanyLicenseCommandHandler(_repo, _user, _access).Handle(new UpdateCompanyLicenseCommand(companyId, request), default);

    [Fact]
    public async Task The_licence_settings_and_prices_are_saved_and_the_cache_is_cleared()
    {
        await Update(new UpdateCompanyLicenseRequest
        {
            DeploymentType = "local", RemoteAccessEnabled = true, OfflineModeEnabled = true, MonthlyPrice = 25m, BaseMonthlyPrice = 40m,
        });

        var license = _db.CompanyLicenses.Single();
        Assert.Equal(DeploymentType.Local, license.DeploymentType);
        Assert.True(license.RemoteAccessEnabled);
        Assert.True(license.OfflineModeEnabled);
        Assert.Equal((25m, 40m), (license.MonthlyPrice, license.BaseMonthlyPrice));
        Assert.Equal(9, license.LastModifiedByUserId);
        _access.Received(1).Invalidate(1);
    }

    [Fact]
    public async Task An_unknown_deployment_type_falls_back_to_cloud()
    {
        await Update(new UpdateCompanyLicenseRequest { DeploymentType = "bulud-yox" });

        Assert.Equal(DeploymentType.Cloud, _db.CompanyLicenses.Single().DeploymentType);
    }

    [Fact]
    public async Task A_new_online_date_resets_the_expiry_notice_and_an_empty_one_changes_nothing()
    {
        var first = DateTime.UtcNow.AddDays(10);
        await Update(new UpdateCompanyLicenseRequest { RemoteAccessExpiresAtUtc = first });
        _db.CompanyLicenses.Single().LastExpiryNoticeDays = 7;
        _db.SaveChanges();

        await Update(new UpdateCompanyLicenseRequest { RemoteAccessExpiresAtUtc = null });
        var license = _db.CompanyLicenses.Single();
        Assert.Equal(first, license.RemoteAccessExpiresAtUtc);
        Assert.Equal(7, license.LastExpiryNoticeDays);

        var later = first.AddDays(30);
        await Update(new UpdateCompanyLicenseRequest { RemoteAccessExpiresAtUtc = later });
        Assert.Equal(later, license.RemoteAccessExpiresAtUtc);
        Assert.Null(license.LastExpiryNoticeDays);
    }

    [Fact]
    public async Task A_company_that_does_not_exist_has_no_licence_to_change()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Update(new UpdateCompanyLicenseRequest(), companyId: 99));
    }

    // ---- issuing a key ----

    private Task<LicenseKeyResponse> Issue(int companyId = 1) =>
        new IssueLicenseKeyCommandHandler(_repo, _companies, _keys, _user, new PlainLicenseKeyVault()).Handle(new IssueLicenseKeyCommand(companyId), default);

    private void PaidUntil(DateTime? until, bool remote = true, bool offline = false)
    {
        _db.CompanyLicenses.Add(new CompanyLicense
        {
            CompanyId = 1, DeploymentType = DeploymentType.Local, RemoteAccessEnabled = remote, OfflineModeEnabled = offline, RemoteAccessExpiresAtUtc = until,
        });
        _db.SaveChanges();
    }

    [Fact]
    public async Task A_key_is_signed_for_the_paid_period_with_what_the_company_bought_and_stored()
    {
        PaidUntil(Soon, remote: true, offline: true);
        _keys.CanIssue.Returns(true);
        LicenseKeyPayload? signed = null;
        _keys.Issue(Arg.Do<LicenseKeyPayload>(p => signed = p)).Returns("KEY-123");

        var response = await Issue();

        Assert.Equal("KEY-123", response.LicenseKey);
        Assert.Equal(Soon, response.ExpiresAtUtc);
        Assert.Equal(("ACME", "Local", true, true, Soon), (signed!.CompanyCode, signed.DeploymentType, signed.RemoteAccess, signed.OfflineMode, signed.ExpiresAtUtc));
        var license = _db.CompanyLicenses.Single();
        Assert.Equal("KEY-123", license.LicenseKey);
        Assert.Equal(Soon, license.LicenseKeyExpiresAtUtc);
    }

    [Fact]
    public async Task A_server_without_the_private_key_cannot_issue_keys()
    {
        PaidUntil(Soon);
        _keys.CanIssue.Returns(false);

        await Assert.ThrowsAsync<BadRequestException>(() => Issue());
        _keys.DidNotReceive().Issue(Arg.Any<LicenseKeyPayload>());
    }

    [Fact]
    public async Task No_key_without_a_payment_and_none_for_a_period_already_over()
    {
        _keys.CanIssue.Returns(true);
        PaidUntil(null);
        await Assert.ThrowsAsync<BadRequestException>(() => Issue());

        _db.CompanyLicenses.Single().RemoteAccessExpiresAtUtc = DateTime.UtcNow.AddDays(-1);
        _db.SaveChanges();
        await Assert.ThrowsAsync<BadRequestException>(() => Issue());
        _keys.DidNotReceive().Issue(Arg.Any<LicenseKeyPayload>());
    }

    // ---- importing a key on a local installation ----

    private static LicenseKeyPayload Payload(string code = "ACME", DateTime? expires = null, bool remote = true, bool offline = true) =>
        new(code, "Şirkət", "Local", remote, offline, expires ?? Soon, DateTime.UtcNow);

    private Task<LicenseStatusResponse> Import(string key = "AB CD\nEF") =>
        new ImportLicenseKeyCommandHandler(_repo, _companies, _keys, _deployment, _access, new PlainLicenseKeyVault(),
            new RegistrationThrottle(new MemoryCache(new MemoryCacheOptions())), Substitute.For<ISecurityAlert>())
            .Handle(new ImportLicenseKeyCommand(new ImportLicenseKeyRequest { LicenseKey = key }), default);

    [Fact]
    public async Task A_signed_key_for_a_company_on_this_installation_is_stored_without_whitespace()
    {
        _deployment.IsLocal.Returns(true);
        _keys.Verify("AB CD\nEF").Returns(Payload(remote: true, offline: false));

        var status = await Import();

        var license = _db.CompanyLicenses.Single();
        Assert.Equal("ABCDEF", license.LicenseKey);
        Assert.Equal(Soon, license.LicenseKeyExpiresAtUtc);
        Assert.Equal(DeploymentType.Local, license.DeploymentType);
        Assert.True(license.RemoteAccessEnabled);
        Assert.False(license.OfflineModeEnabled);
        Assert.True(status.IsLocalInstallation);
        _access.Received(1).Invalidate(1);
    }

    [Fact]
    public async Task A_cloud_server_refuses_to_import_a_key_at_all()
    {
        _deployment.IsLocal.Returns(false);
        _keys.Verify(Arg.Any<string>()).Returns(Payload());

        await Assert.ThrowsAsync<BadRequestException>(() => Import());
        _keys.DidNotReceive().Verify(Arg.Any<string>());
        Assert.Empty(_db.CompanyLicenses);
    }

    [Fact]
    public async Task A_key_with_a_bad_signature_an_old_date_or_a_foreign_company_is_refused()
    {
        _deployment.IsLocal.Returns(true);

        _keys.Verify(Arg.Any<string>()).Returns((LicenseKeyPayload?)null);
        await Assert.ThrowsAsync<BadRequestException>(() => Import());

        _keys.Verify(Arg.Any<string>()).Returns(Payload(expires: DateTime.UtcNow.AddMinutes(-1)));
        await Assert.ThrowsAsync<BadRequestException>(() => Import());

        _keys.Verify(Arg.Any<string>()).Returns(Payload(code: "NOPE"));
        await Assert.ThrowsAsync<BadRequestException>(() => Import());

        Assert.Empty(_db.CompanyLicenses);
    }

    [Fact]
    public async Task An_older_key_never_replaces_a_newer_one()
    {
        _deployment.IsLocal.Returns(true);
        _keys.Verify(Arg.Any<string>()).Returns(Payload(expires: Soon.AddDays(60)));
        await Import("NEW");

        _keys.Verify(Arg.Any<string>()).Returns(Payload(expires: Soon));
        await Assert.ThrowsAsync<BadRequestException>(() => Import("OLD"));

        var license = _db.CompanyLicenses.Single();
        Assert.Equal("NEW", license.LicenseKey);
        Assert.Equal(Soon.AddDays(60), license.LicenseKeyExpiresAtUtc);
    }
}
