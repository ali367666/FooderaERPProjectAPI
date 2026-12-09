using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.DeliveryIntegration.Commands;
using Application.DeliveryIntegration.Dtos;
using Application.FiscalDevice.Commands;
using Application.FiscalDevice.Dtos;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class FiscalAndDeliveryTests
{
    private const string ValidProfile = "{\"sale\":{\"url\":\"https://kassa.local/sale\"}}";

    private readonly IFiscalDeviceRepository _fiscal = Substitute.For<IFiscalDeviceRepository>();
    private readonly IDeliveryIntegrationRepository _delivery = Substitute.For<IDeliveryIntegrationRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public FiscalAndDeliveryTests()
    {
        _user.CompanyId.Returns(1);
        _restaurants.GetByIdAsync(7, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 7, CompanyId = 1 });
        _restaurants.GetByIdAsync(8, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 8, CompanyId = 2 });
    }

    private Task<FiscalDeviceResponse> CreateFiscal(Action<CreateFiscalDeviceRequest>? tweak = null)
    {
        var r = new CreateFiscalDeviceRequest { RestaurantId = 7, Name = " Kassa " , ConnectionInfo = " ", Settings = null };
        tweak?.Invoke(r);
        return new CreateFiscalDeviceCommandHandler(_fiscal, _restaurants, _user).Handle(new CreateFiscalDeviceCommand(r), default);
    }

    private Task<FiscalDeviceResponse> UpdateFiscal(Action<UpdateFiscalDeviceRequest>? tweak = null, int id = 5)
    {
        var r = new UpdateFiscalDeviceRequest { Id = id, Name = " Yeni ", Provider = FiscalDeviceProvider.Other };
        tweak?.Invoke(r);
        return new UpdateFiscalDeviceCommandHandler(_fiscal, _user).Handle(new UpdateFiscalDeviceCommand(r), default);
    }

    [Fact]
    public async Task A_fiscal_device_is_created_trimmed_under_the_company()
    {
        var r = await CreateFiscal();
        await _fiscal.Received(1).AddAsync(
            Arg.Is<FiscalDevice>(d => d.CompanyId == 1 && d.RestaurantId == 7 && d.Name == "Kassa" && d.ConnectionInfo == null),
            Arg.Any<CancellationToken>());
        Assert.Null(r.Settings);   // settings are hidden from everyone but the SuperAdmin
    }

    [Fact]
    public async Task A_fiscal_device_needs_a_branch_of_the_company_and_a_unique_name()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateFiscal(r => r.RestaurantId = 8));
        await Assert.ThrowsAsync<NotFoundException>(() => CreateFiscal(r => r.RestaurantId = 99));
        _fiscal.ExistsByNameAsync(7, "Kassa", null, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => CreateFiscal());
        await _fiscal.DidNotReceive().AddAsync(Arg.Any<FiscalDevice>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Only_the_superadmin_may_send_device_settings()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => CreateFiscal(r => r.Settings = ValidProfile));

        _user.IsSuperAdmin.Returns(true);
        _user.CompanyId.Returns(1);
        var r = await CreateFiscal(x => { x.Provider = FiscalDeviceProvider.CustomHttp; x.Settings = ValidProfile; });
        Assert.Equal(ValidProfile, r.Settings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not json")]
    [InlineData("{\"return\":{\"url\":\"https://x\"}}")]
    [InlineData("{\"sale\":{\"url\":\"ftp://x\"}}")]
    public async Task A_custom_http_device_needs_a_valid_profile(string? settings)
    {
        _user.IsSuperAdmin.Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => CreateFiscal(r => { r.Provider = FiscalDeviceProvider.CustomHttp; r.Settings = settings; }));
    }

    [Fact]
    public async Task Updating_keeps_saved_settings_for_a_tenant_admin_and_refuses_a_change()
    {
        var device = new FiscalDevice { Id = 5, CompanyId = 1, RestaurantId = 7, Name = "Old", Settings = ValidProfile };
        _fiscal.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(device);

        await UpdateFiscal(r => r.IsActive = false);

        Assert.Equal("Yeni", device.Name);
        Assert.False(device.IsActive);
        Assert.Equal(ValidProfile, device.Settings);

        await Assert.ThrowsAsync<BadRequestException>(() => UpdateFiscal(r => r.Settings = "{\"sale\":{\"url\":\"https://evil\"}}"));
        Assert.Equal(ValidProfile, device.Settings);
    }

    [Fact]
    public async Task Updating_a_missing_fiscal_device_or_a_taken_name_is_refused()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => UpdateFiscal(id: 99));

        _fiscal.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new FiscalDevice { Id = 5, CompanyId = 1, RestaurantId = 7 });
        _fiscal.ExistsByNameAsync(7, "Yeni", 5, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => UpdateFiscal());
    }

    [Fact]
    public async Task Deleting_a_fiscal_device_needs_one_of_the_callers_company()
    {
        var device = new FiscalDevice { Id = 5, CompanyId = 1 };
        _fiscal.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(device);
        var h = new DeleteFiscalDeviceCommandHandler(_fiscal, _user);

        await h.Handle(new DeleteFiscalDeviceCommand(5), default);
        _fiscal.Received(1).Delete(device);
        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new DeleteFiscalDeviceCommand(6), default));
    }

    private Task<DeliveryIntegrationResponse> CreateDelivery(Action<CreateDeliveryIntegrationRequest>? tweak = null)
    {
        var r = new CreateDeliveryIntegrationRequest { RestaurantId = 7, Name = " Wolt ", ExternalVenueId = " v1 ", ApiKey = " ", WebhookSecret = " s " };
        tweak?.Invoke(r);
        return new CreateDeliveryIntegrationCommandHandler(_delivery, _restaurants, _user).Handle(new CreateDeliveryIntegrationCommand(r), default);
    }

    [Fact]
    public async Task A_delivery_integration_is_created_trimmed_with_blank_values_as_null()
    {
        await CreateDelivery();
        await _delivery.Received(1).AddAsync(
            Arg.Is<DeliveryIntegration>(d => d.CompanyId == 1 && d.Name == "Wolt" && d.ExternalVenueId == "v1" && d.ApiKey == null && d.WebhookSecret == "s"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_delivery_integration_needs_a_branch_of_the_company_and_a_unique_name()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => CreateDelivery(r => r.RestaurantId = 8));
        _delivery.ExistsByNameAsync(7, "Wolt", null, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => CreateDelivery());
        await _delivery.DidNotReceive().AddAsync(Arg.Any<DeliveryIntegration>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_delivery_integration_can_be_updated_and_deleted_only_within_the_company()
    {
        var item = new DeliveryIntegration { Id = 5, CompanyId = 1, RestaurantId = 7, Name = "Old", ApiKey = "k" };
        _delivery.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(item);

        var upd = new UpdateDeliveryIntegrationCommandHandler(_delivery, _user);
        await upd.Handle(new UpdateDeliveryIntegrationCommand(new UpdateDeliveryIntegrationRequest { Id = 5, Name = " Yeni ", ApiKey = " ", IsActive = false }), default);
        Assert.Equal("Yeni", item.Name);
        Assert.Equal("k", item.ApiKey);                  // a blank field keeps the saved key
        Assert.False(item.IsActive);
        _delivery.Received(1).Update(item);

        await Assert.ThrowsAsync<NotFoundException>(() =>
            upd.Handle(new UpdateDeliveryIntegrationCommand(new UpdateDeliveryIntegrationRequest { Id = 9, Name = "x" }), default));

        _delivery.ExistsByNameAsync(7, "Taken", 5, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() =>
            upd.Handle(new UpdateDeliveryIntegrationCommand(new UpdateDeliveryIntegrationRequest { Id = 5, Name = "Taken" }), default));

        var del = new DeleteDeliveryIntegrationCommandHandler(_delivery, _user);
        await del.Handle(new DeleteDeliveryIntegrationCommand(5), default);
        _delivery.Received(1).Delete(item);
        await Assert.ThrowsAsync<NotFoundException>(() => del.Handle(new DeleteDeliveryIntegrationCommand(9), default));
    }

    [Fact]
    public async Task The_response_never_carries_the_secrets_only_whether_they_exist_and_their_last_characters()
    {
        var item = new DeliveryIntegration { Id = 5, CompanyId = 1, RestaurantId = 7, Name = "Wolt", ApiKey = "key-abcdef1234", WebhookSecret = "tiny" };
        _delivery.GetAllByRestaurantAsync(1, 7, Arg.Any<CancellationToken>()).Returns(new List<DeliveryIntegration> { item, new() { Id = 6, Name = "Empty" } });

        var r = await new Application.DeliveryIntegration.Queries.GetAllDeliveryIntegrationsQueryHandler(_delivery, _user)
            .Handle(new Application.DeliveryIntegration.Queries.GetAllDeliveryIntegrationsQuery(7), default);

        Assert.Equal((true, "••••1234", true, "••••"), (r[0].HasApiKey, r[0].ApiKeyHint, r[0].HasWebhookSecret, r[0].WebhookSecretHint));   // a short secret shows nothing of itself
        Assert.Equal((false, null, false, null), (r[1].HasApiKey, r[1].ApiKeyHint, r[1].HasWebhookSecret, r[1].WebhookSecretHint));
        var json = System.Text.Json.JsonSerializer.Serialize(r);
        Assert.DoesNotContain("abcdef", json);
        Assert.DoesNotContain("tiny", json);
    }

    [Fact]
    public async Task An_update_replaces_a_secret_only_when_a_new_one_is_given_and_removes_it_only_when_asked()
    {
        var item = new DeliveryIntegration { Id = 5, CompanyId = 1, RestaurantId = 7, Name = "Old", ApiKey = "old-key", WebhookSecret = "old-secret" };
        _delivery.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(item);
        var upd = new UpdateDeliveryIntegrationCommandHandler(_delivery, _user);

        await upd.Handle(new UpdateDeliveryIntegrationCommand(new UpdateDeliveryIntegrationRequest { Id = 5, Name = "Old" }), default);
        Assert.Equal(("old-key", "old-secret"), (item.ApiKey, item.WebhookSecret));

        await upd.Handle(new UpdateDeliveryIntegrationCommand(new UpdateDeliveryIntegrationRequest { Id = 5, Name = "Old", ApiKey = " new-key " }), default);
        Assert.Equal(("new-key", "old-secret"), (item.ApiKey, item.WebhookSecret));

        var r = await upd.Handle(new UpdateDeliveryIntegrationCommand(new UpdateDeliveryIntegrationRequest { Id = 5, Name = "Old", ClearWebhookSecret = true }), default);
        Assert.Equal(("new-key", null), (item.ApiKey, item.WebhookSecret));
        Assert.False(r.HasWebhookSecret);

        await upd.Handle(new UpdateDeliveryIntegrationCommand(new UpdateDeliveryIntegrationRequest { Id = 5, Name = "Old", ClearApiKey = true, ApiKey = "ignored" }), default);
        Assert.Null(item.ApiKey);                          // removing wins over a value typed in the same request
    }
}
