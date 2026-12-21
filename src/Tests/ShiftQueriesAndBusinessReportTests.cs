using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Application.Reports.Dtos;
using Application.Reports.Queries;
using Application.Shift.Dtos;
using Application.Shift.Queries;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;
using Sh = Domain.Entities.Shift;

namespace Tests;

public class ShiftQueriesAndBusinessReportTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly IShiftRepository _shifts = Substitute.For<IShiftRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly ISaleReturnRepository _returns = Substitute.For<ISaleReturnRepository>();
    private readonly IOrderPaymentRepository _payments = Substitute.For<IOrderPaymentRepository>();

    public ShiftQueriesAndBusinessReportTests() => _user.CompanyId.Returns(1);

    // ---- current shift ----

    private static Sh OpenShift() => new()
    {
        Id = 3, RestaurantId = 4, OpenedByUserId = 8, OpenedAt = new DateTime(2026, 3, 1, 6, 0, 0, DateTimeKind.Utc), OpeningCashAmount = 50m, IsOpen = true,
    };

    [Fact]
    public async Task The_open_shift_of_a_branch_is_returned_with_its_opening_figures()
    {
        _shifts.GetOpenShiftAsync(1, 4, Arg.Any<CancellationToken>()).Returns(OpenShift());

        var r = await new GetCurrentShiftQueryHandler(_shifts, _settings, _user).Handle(new GetCurrentShiftQuery(4), default);

        Assert.Equal((3, 4, 8, 50m, true), (r!.Id, r.RestaurantId, r.OpenedByUserId, r.OpeningCashAmount, r.IsOpen));
    }

    [Fact]
    public async Task There_is_no_current_shift_when_none_is_open_or_when_the_company_works_by_calendar_days()
    {
        var h = new GetCurrentShiftQueryHandler(_shifts, _settings, _user);
        Assert.Null(await h.Handle(new GetCurrentShiftQuery(4), default));                 // nothing open

        _shifts.GetOpenShiftAsync(1, 4, Arg.Any<CancellationToken>()).Returns(OpenShift());
        _shifts.ClearReceivedCalls();
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { OpeningTime = TimeSpan.FromHours(9) });
        Assert.Null(await h.Handle(new GetCurrentShiftQuery(4), default));                 // an opening time means days, not shifts
        await _shifts.DidNotReceiveWithAnyArgs().GetOpenShiftAsync(default, default, default);

        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { OpeningTime = null });
        Assert.NotNull(await h.Handle(new GetCurrentShiftQuery(4), default));
    }

    // ---- Z report ----

    private GetZReportQueryHandler Z() => new(_shifts, _orders, _returns, _payments, _user);

    private static Order Paid(int id, decimal total, PaymentMethod? method, decimal discount = 0m, decimal? service = null) =>
        new() { Id = id, TotalAmount = total, DiscountAmount = discount, ServiceChargeAmount = service, PaymentMethod = method };

    [Fact]
    public async Task The_z_report_adds_up_paid_orders_returns_and_the_payment_methods_of_a_closed_shift()
    {
        var opened = new DateTime(2026, 3, 1, 6, 0, 0, DateTimeKind.Utc);
        var closed = opened.AddHours(10);
        _shifts.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(new Sh
        { Id = 3, RestaurantId = 4, OpenedAt = opened, ClosedAt = closed, OpeningCashAmount = 50m, ClosingCashAmount = 300m, IsOpen = false });
        _orders.GetPaidBetweenAsync(1, 4, opened, closed, Arg.Any<CancellationToken>()).Returns(new List<Order>
        {
            Paid(1, 100m, PaymentMethod.Cash, discount: 5m, service: 10m),
            Paid(2, 60m, PaymentMethod.Cash),
            Paid(3, 40m, PaymentMethod.Card, service: 4m),
            Paid(4, 20m, null),
        });
        _returns.GetBetweenAsync(1, 4, opened, closed, Arg.Any<CancellationToken>()).Returns(new List<SaleReturn>
        {
            new() { PaymentMethod = PaymentMethod.Cash, TotalAmount = 15m },
            new() { PaymentMethod = PaymentMethod.Cash, TotalAmount = 5m },
        });
        _payments.GetCardBankTotalsAsync(Arg.Any<List<int>>(), Arg.Any<CancellationToken>())
            .Returns(new List<ZReportBankBreakdown> { new() { BankName = "Kapital", PaymentCount = 1, TotalAmount = 40m } });

        var r = await Z().Handle(new GetZReportQuery(3), default);

        Assert.Equal((4, 220m, 5m, 14m), (r.OrderCount, r.GrossTotal, r.TotalDiscount, r.TotalServiceCharge));
        Assert.Equal((2, 20m, 200m), (r.ReturnCount, r.TotalReturns, r.NetTotal));
        Assert.Equal((50m, 300m, closed), (r.OpeningCashAmount, r.ClosingCashAmount, r.ClosedAt));
        var cash = r.PaymentBreakdown.Single(x => x.PaymentMethod == "Cash");
        Assert.Equal((2, 160m), (cash.OrderCount, cash.TotalAmount));
        Assert.Equal(20m, r.PaymentBreakdown.Single(x => x.PaymentMethod == "Naməlum").TotalAmount);
        Assert.Equal((2, 20m), (r.ReturnBreakdown.Single().OrderCount, r.ReturnBreakdown.Single().TotalAmount));
        Assert.Equal("Kapital", r.BankBreakdown.Single().BankName);
        await _payments.Received(1).GetCardBankTotalsAsync(Arg.Is<List<int>>(ids => ids.SequenceEqual(new[] { 1, 2, 3, 4 })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_z_report_of_a_shift_still_open_runs_until_now_and_a_missing_shift_is_refused()
    {
        var opened = DateTime.UtcNow.AddHours(-3);
        _shifts.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(new Sh { Id = 3, RestaurantId = 4, OpenedAt = opened, IsOpen = true });
        _orders.GetPaidBetweenAsync(default, default, default, default, default).ReturnsForAnyArgs(new List<Order>());
        _returns.GetBetweenAsync(default, default, default, default, default).ReturnsForAnyArgs(new List<SaleReturn>());
        _payments.GetCardBankTotalsAsync(default!, default).ReturnsForAnyArgs(new List<ZReportBankBreakdown>());

        var r = await Z().Handle(new GetZReportQuery(3), default);

        Assert.Null(r.ClosedAt);
        Assert.Equal((0, 0m, 0m), (r.OrderCount, r.GrossTotal, r.NetTotal));
        await _orders.Received(1).GetPaidBetweenAsync(1, 4, opened, Arg.Is<DateTime>(to => to >= opened.AddHours(3) && to <= DateTime.UtcNow), Arg.Any<CancellationToken>());

        await Assert.ThrowsAnyAsync<Exception>(() => Z().Handle(new GetZReportQuery(99), default));
    }

    // ---- business report ----

    private readonly IReportsRepository _reports = Substitute.For<IReportsRepository>();

    [Fact]
    public async Task The_business_report_is_built_for_the_resolved_window_using_the_companys_day_start()
    {
        var expected = new BusinessReportResponse();
        _reports.GetBusinessReportAsync(default, default!, default!, default).ReturnsForAnyArgs(expected);
        var h = new GetBusinessReportQueryHandler(_reports, _settings, _user);
        var req = new BusinessReportRequest { Period = ReportPeriod.Custom, From = new DateTime(2026, 3, 1), To = new DateTime(2026, 3, 2) };

        // no opening time → the 06:00 business day
        Assert.Same(expected, await h.Handle(new GetBusinessReportQuery(req), default));
        var expectedWindow = ReportPeriodResolver.Resolve(req, Application.Common.Helpers.BusinessTime.Now, ReportPeriodResolver.DayStart);
        await _reports.Received(1).GetBusinessReportAsync(1, req, Arg.Is<ReportWindow>(w => w == expectedWindow), Arg.Any<CancellationToken>());
        Assert.Equal(new DateTime(2026, 3, 1, 6, 0, 0), expectedWindow.FromLocal);

        // an opening time → calendar days from midnight
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { OpeningTime = TimeSpan.FromHours(9) });
        await h.Handle(new GetBusinessReportQuery(req), default);
        await _reports.Received(1).GetBusinessReportAsync(1, req, Arg.Is<ReportWindow>(w => w.FromLocal == new DateTime(2026, 3, 1)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_bad_custom_period_is_refused_before_the_report_is_built()
    {
        var h = new GetBusinessReportQueryHandler(_reports, _settings, _user);

        await Assert.ThrowsAsync<Application.Common.Exceptions.BadRequestException>(() =>
            h.Handle(new GetBusinessReportQuery(new BusinessReportRequest { Period = ReportPeriod.Custom }), default));
        await Assert.ThrowsAsync<Application.Common.Exceptions.BadRequestException>(() =>
            h.Handle(new GetBusinessReportQuery(new BusinessReportRequest { Period = ReportPeriod.Custom, From = new DateTime(2026, 3, 5), To = new DateTime(2026, 3, 1) }), default));
        await _reports.DidNotReceiveWithAnyArgs().GetBusinessReportAsync(default, default!, default!, default);
    }
}
