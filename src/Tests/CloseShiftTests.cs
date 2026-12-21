using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Shift.Commands;
using Application.Shift.Dtos;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class CloseShiftTests
{
    private sealed class Fixture
    {
        public IShiftRepository Shifts = Substitute.For<IShiftRepository>();
        public IOrderRepository Orders = Substitute.For<IOrderRepository>();
        public ISaleReturnRepository Returns = Substitute.For<ISaleReturnRepository>();
        public IOrderPaymentRepository Payments = Substitute.For<IOrderPaymentRepository>();
        public ICompanySettingsRepository Settings = Substitute.For<ICompanySettingsRepository>();
        public ICurrentUserService User = Substitute.For<ICurrentUserService>();

        public Fixture(Shift? shift, List<Order>? paid = null, List<SaleReturn>? returns = null, CompanySettings? settings = null)
        {
            User.CompanyId.Returns(1);
            User.UserId.Returns(5);
            Shifts.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(shift);
            Settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(settings);
            Orders.GetPaidBetweenAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(paid ?? new List<Order>());
            Returns.GetBetweenAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
                .Returns(returns ?? new List<SaleReturn>());
            Payments.GetCardBankTotalsAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<ZReportBankBreakdown>());
        }

        public CloseShiftCommandHandler Handler() => new(Shifts, Orders, Returns, Payments, Settings, User);
    }

    private static Shift OpenShift() => new() { Id = 3, CompanyId = 1, RestaurantId = 2, IsOpen = true, OpenedAt = DateTime.UtcNow.AddHours(-8), OpeningCashAmount = 100m };

    private static Order Paid(decimal total, PaymentMethod method, decimal discount = 0, decimal? service = null) =>
        new() { Id = Random.Shared.Next(1, 100000), TotalAmount = total, PaymentMethod = method, DiscountAmount = discount, ServiceChargeAmount = service };

    private static CloseShiftCommand Cmd(decimal cash = 250m) => new(3, new CloseShiftRequest { ClosingCashAmount = cash });

    [Fact]
    public async Task Closing_a_shift_marks_it_closed_with_who_and_when()
    {
        var shift = OpenShift();
        var f = new Fixture(shift);

        await f.Handler().Handle(Cmd(300m), default);

        Assert.False(shift.IsOpen);
        Assert.Equal(5, shift.ClosedByUserId);
        Assert.Equal(300m, shift.ClosingCashAmount);
        Assert.NotNull(shift.ClosedAt);
        await f.Shifts.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_z_report_adds_up_sales_discounts_and_service_charges()
    {
        var f = new Fixture(OpenShift(), paid: new()
        {
            Paid(30m, PaymentMethod.Cash, discount: 2m, service: 1m),
            Paid(20m, PaymentMethod.Cash),
            Paid(50m, PaymentMethod.Card, discount: 5m),
        });

        var report = await f.Handler().Handle(Cmd(), default);

        Assert.Equal(3, report.OrderCount);
        Assert.Equal(100m, report.GrossTotal);
        Assert.Equal(7m, report.TotalDiscount);
        Assert.Equal(1m, report.TotalServiceCharge);
        Assert.Equal(2, report.PaymentBreakdown.Count);
        Assert.Equal(50m, report.PaymentBreakdown.Single(p => p.PaymentMethod == "Cash").TotalAmount);
        Assert.Equal(2, report.PaymentBreakdown.Single(p => p.PaymentMethod == "Cash").OrderCount);
    }

    [Fact]
    public async Task Returns_are_taken_off_the_net_total()
    {
        var f = new Fixture(OpenShift(),
            paid: new() { Paid(100m, PaymentMethod.Cash) },
            returns: new() { new SaleReturn { TotalAmount = 15m, PaymentMethod = PaymentMethod.Cash }, new SaleReturn { TotalAmount = 5m, PaymentMethod = PaymentMethod.Card } });

        var report = await f.Handler().Handle(Cmd(), default);

        Assert.Equal(2, report.ReturnCount);
        Assert.Equal(20m, report.TotalReturns);
        Assert.Equal(80m, report.NetTotal);
        Assert.Equal(2, report.ReturnBreakdown.Count);
    }

    [Fact]
    public async Task An_empty_shift_gives_a_zero_report()
    {
        var report = await new Fixture(OpenShift()).Handler().Handle(Cmd(), default);

        Assert.Equal(0, report.OrderCount);
        Assert.Equal(0m, report.GrossTotal);
        Assert.Equal(0m, report.NetTotal);
    }

    [Fact]
    public async Task An_already_closed_shift_cannot_be_closed_again()
    {
        var shift = OpenShift();
        shift.IsOpen = false;
        var f = new Fixture(shift);

        await Assert.ThrowsAnyAsync<Exception>(() => f.Handler().Handle(Cmd(), default));
        await f.Shifts.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_missing_shift_is_reported()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new Fixture(null).Handler().Handle(Cmd(), default));
    }

    [Fact]
    public async Task A_company_that_works_by_the_day_has_nothing_to_close()
    {
        var f = new Fixture(OpenShift(), settings: new CompanySettings { OpeningTime = TimeSpan.FromHours(9) });
        await Assert.ThrowsAsync<BadRequestException>(() => f.Handler().Handle(Cmd(), default));
    }
}
