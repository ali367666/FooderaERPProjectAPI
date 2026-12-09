using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.DeliveryIntegration.Queries;
using Application.Discounts.Dtos;
using Application.Discounts.Dtos.Response;
using Application.Discounts.Queries;
using Application.Discounts.Queries.GetDiscountCards;
using Application.Fiscal.Models;
using Application.FiscalDevice.Commands.CheckConnection;
using Application.FiscalDevice.Queries;
using Application.ScaleDevice.Queries;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class DiscountAndDeviceQueriesTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public DiscountAndDeviceQueriesTests() => _user.CompanyId.Returns(1);

    // ---- discounts ----

    private readonly IDiscountRepository _discounts = Substitute.For<IDiscountRepository>();

    private static Discount D(int id, Action<Discount>? tweak = null)
    {
        var today = BusinessTime.Now.Date;
        var d = new Discount
        {
            Id = id, Code = $"C{id}", Name = $"Discount {id}", Type = DiscountType.Percentage, Value = 10m, IsActive = true,
            StartDate = today.AddDays(-1), EndDate = today.AddDays(1),
        };
        tweak?.Invoke(d);
        return d;
    }

    [Fact]
    public async Task Discounts_are_listed_newest_first_with_their_type_and_formatted_times()
    {
        _discounts.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Discount>
        {
            D(1), D(3, d => { d.Type = DiscountType.FixedAmount; d.StartTime = TimeSpan.FromHours(17); d.EndTime = new TimeSpan(19, 30, 0); }), D(2),
        });

        var r = await new GetAllDiscountsQueryHandler(_discounts, _user).Handle(new GetAllDiscountsQuery(), default);

        Assert.Equal(new[] { 3, 2, 1 }, r.Select(x => x.Id));
        Assert.Equal(("FixedAmount", "17:00", "19:30"), (r[0].Type, r[0].StartTime, r[0].EndTime));
        Assert.Null(r[1].StartTime);
    }

    [Fact]
    public async Task A_discount_is_currently_valid_only_while_active_within_its_dates_and_not_used_up()
    {
        var today = BusinessTime.Now.Date;
        _discounts.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Discount>
        {
            D(1),
            D(2, d => d.IsActive = false),
            D(3, d => d.EndDate = today.AddDays(-1)),                       // over
            D(4, d => d.StartDate = today.AddDays(1)),                      // not yet
            D(5, d => { d.MaxUsageCount = 10; d.UsedCount = 10; }),         // used up
            D(6, d => { d.MaxUsageCount = 10; d.UsedCount = 9; }),
            D(7, d => d.StartDate = d.EndDate = today),                     // today on the business clock, whatever UTC says
        });

        var r = (await new GetAllDiscountsQueryHandler(_discounts, _user).Handle(new GetAllDiscountsQuery(), default)).ToDictionary(x => x.Id);

        Assert.Equal(new[] { true, false, false, false, false, true, true }, Enumerable.Range(1, 7).Select(i => r[i].IsCurrentlyValid));
    }

    [Fact]
    public async Task A_happy_hour_is_valid_only_inside_its_window_including_one_that_runs_past_midnight()
    {
        var now = BusinessTime.Now.TimeOfDay;
        TimeSpan At(double hours) => TimeSpan.FromHours(((now.TotalHours + hours) % 24 + 24) % 24);
        _discounts.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Discount>
        {
            D(1, d => { d.StartTime = At(-2); d.EndTime = At(2); }),         // around now (may itself wrap midnight)
            D(2, d => { d.StartTime = At(2); d.EndTime = At(3); }),          // later today
            D(3, d => { d.StartTime = At(-3); d.EndTime = At(-2); }),        // earlier
            D(4, d => { d.StartTime = At(1); d.EndTime = At(-1); }),         // overnight window from an hour from now to an hour ago: now is the one gap
            D(6, d => { d.StartTime = At(-1); d.EndTime = At(-2); }),        // overnight window that does cover now
            D(5, d => { d.StartTime = TimeSpan.FromHours(5); }),             // only one end set: no time limit
        });

        var r = (await new GetAllDiscountsQueryHandler(_discounts, _user).Handle(new GetAllDiscountsQuery(), default)).ToDictionary(x => x.Id);

        Assert.True(r[1].IsCurrentlyValid);
        Assert.False(r[2].IsCurrentlyValid);
        Assert.False(r[3].IsCurrentlyValid);
        Assert.False(r[4].IsCurrentlyValid);
        Assert.True(r[6].IsCurrentlyValid);
        Assert.True(r[5].IsCurrentlyValid);
    }

    [Fact]
    public async Task Discount_cards_are_counted_from_the_business_today_and_the_start_of_the_business_month()
    {
        var cards = new DiscountCards(3, 1, 2, 9);
        _discounts.GetCardsAsync(Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(cards);

        var r = await new GetDiscountCardsQueryHandler(_discounts, _user).Handle(new GetDiscountCardsQuery(), default);

        Assert.Equal(cards, r);
        var now = BusinessTime.Now;
        await _discounts.Received(1).GetCardsAsync(1, now.Date, BusinessTime.ToUtc(new DateTime(now.Year, now.Month, 1)), Arg.Any<CancellationToken>());
    }

    // ---- devices ----

    [Fact]
    public async Task Fiscal_devices_of_a_branch_show_their_settings_only_to_a_super_admin()
    {
        var repo = Substitute.For<IFiscalDeviceRepository>();
        repo.GetAllByRestaurantAsync(1, 4, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.FiscalDevice>
        {
            new() { Id = 1, RestaurantId = 4, Name = "Kassa", Provider = FiscalDeviceProvider.Other, ConnectionInfo = "10.0.0.5", Settings = "{\"key\":\"secret\"}", IsActive = true },
        });
        var h = new GetAllFiscalDevicesQueryHandler(repo, _user);

        var tenant = (await h.Handle(new GetAllFiscalDevicesQuery(4), default)).Single();
        Assert.Equal(("Kassa", "10.0.0.5", true), (tenant.Name, tenant.ConnectionInfo, tenant.IsActive));
        Assert.Null(tenant.Settings);

        _user.IsSuperAdmin.Returns(true);
        Assert.Equal("{\"key\":\"secret\"}", (await h.Handle(new GetAllFiscalDevicesQuery(4), default)).Single().Settings);
    }

    [Fact]
    public async Task Checking_a_fiscal_device_reports_whether_it_answers_and_why_not()
    {
        var repo = Substitute.For<IFiscalDeviceRepository>();
        var gateway = Substitute.For<IFiscalGateway>();
        var device = new Domain.Entities.FiscalDevice { Id = 1 };
        repo.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(device);
        var h = new CheckFiscalDeviceConnectionCommandHandler(repo, gateway, _user);

        gateway.CheckConnectionAsync(device, Arg.Any<CancellationToken>()).Returns(FiscalResult.Confirmed(null));
        var ok = await h.Handle(new CheckFiscalDeviceConnectionCommand(1), default);
        Assert.Equal((true, StoreFiscalStatus.Confirmed, "Cihazla bağlantı var."), (ok.Connected, ok.Status, ok.Message));

        gateway.CheckConnectionAsync(device, Arg.Any<CancellationToken>()).Returns(FiscalResult.Failed("timeout"));
        var bad = await h.Handle(new CheckFiscalDeviceConnectionCommand(1), default);
        Assert.Equal((false, StoreFiscalStatus.Failed, "timeout"), (bad.Connected, bad.Status, bad.Message));

        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new CheckFiscalDeviceConnectionCommand(99), default));
    }

    [Fact]
    public async Task Scale_devices_and_delivery_integrations_of_a_branch_are_listed_for_the_callers_company()
    {
        var scales = Substitute.For<IScaleDeviceRepository>();
        scales.GetAllByRestaurantAsync(1, 4, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.ScaleDevice>
        {
            new() { Id = 1, RestaurantId = 4, Name = "Scale", Brand = "Digi", ReadHost = "10.0.0.9", ReadPort = 4001, ExportDelimiter = ";", IsActive = true },
        });
        var s = (await new GetAllScaleDevicesQueryHandler(scales, _user).Handle(new GetAllScaleDevicesQuery(4), default)).Single();
        Assert.Equal(("Scale", "Digi", "10.0.0.9", 4001, ";"), (s.Name, s.Brand, s.ReadHost, s.ReadPort, s.ExportDelimiter));

        var integrations = Substitute.For<IDeliveryIntegrationRepository>();
        integrations.GetAllByRestaurantAsync(1, 4, Arg.Any<CancellationToken>()).Returns(new List<Domain.Entities.DeliveryIntegration>
        {
            new() { Id = 1, RestaurantId = 4, Name = "Wolt", ExternalVenueId = "v-1", ApiKey = "k", WebhookSecret = "w", IsActive = true },
        });
        var d = (await new GetAllDeliveryIntegrationsQueryHandler(integrations, _user).Handle(new GetAllDeliveryIntegrationsQuery(4), default)).Single();
        Assert.Equal(("Wolt", "v-1", true), (d.Name, d.ExternalVenueId, d.IsActive));
    }
}
