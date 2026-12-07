using Application.Analytics;
using Application.Analytics.Dtos;
using Application.Analytics.Queries;
using Application.Analytics.Queries.SearchSalesReceipts;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Entities;
using NSubstitute;
using Xunit;

namespace Tests;

public class AnalyticsQueriesAndMathTests
{
    private readonly IAnalyticsRepository _analytics = Substitute.For<IAnalyticsRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public AnalyticsQueriesAndMathTests() => _user.CompanyId.Returns(7);

    // ---- handlers ----

    [Fact]
    public async Task The_dashboard_and_food_cost_are_read_for_the_callers_company()
    {
        var dash = new DashboardAnalyticsResponse();
        var cost = new List<FoodCostResponse> { new() { MenuItemId = 1, MenuItemName = "Plov" } };
        _analytics.GetDashboardAsync(7, Arg.Any<CancellationToken>()).Returns(dash);
        _analytics.GetFoodCostAsync(7, Arg.Any<CancellationToken>()).Returns(cost);

        Assert.Same(dash, await new GetDashboardAnalyticsQueryHandler(_analytics, _user).Handle(new GetDashboardAnalyticsQuery(), default));
        Assert.Same(cost, await new GetFoodCostQueryHandler(_analytics, _user).Handle(new GetFoodCostQuery(), default));
    }

    [Fact]
    public async Task The_sales_report_gets_its_insights_added_using_the_companys_day_start()
    {
        var from = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(7);
        var report = new SalesReportResponse { From = from, To = to };
        _analytics.GetSalesReportAsync(7, from, to, null, Arg.Any<CancellationToken>()).Returns(report);
        _settings.GetByCompanyIdAsync(7, Arg.Any<CancellationToken>()).Returns(new CompanySettings { OpeningTime = TimeSpan.FromHours(6) });

        var r = await new GetSalesReportQueryHandler(_analytics, _settings, _user).Handle(new GetSalesReportQuery(from, to), default);

        Assert.Same(report, r);
        await _analytics.Received(1).AddSalesInsightsAsync(7, report, ReportPeriodResolver.DayStartFor(new CompanySettings { OpeningTime = TimeSpan.FromHours(6) }), null, Arg.Any<CancellationToken>());
    }

    private SearchSalesReceiptsQueryHandler Search() => new(_analytics, _user);

    private static SalesReceiptFilter Filter(Action<SalesReceiptFilter>? tweak = null)
    {
        var f = new SalesReceiptFilter { From = new DateTime(2026, 3, 1), To = new DateTime(2026, 3, 2) };
        tweak?.Invoke(f);
        return f;
    }

    [Fact]
    public async Task A_receipt_search_with_an_inconsistent_filter_is_refused_before_touching_the_data()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Search().Handle(new SearchSalesReceiptsQuery(Filter(f => f.To = f.From)), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Search().Handle(new SearchSalesReceiptsQuery(Filter(f => { f.MinAmount = 10; f.MaxAmount = 5; })), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Search().Handle(new SearchSalesReceiptsQuery(Filter(f => { f.FromTime = TimeSpan.FromHours(24); f.ToTime = TimeSpan.FromHours(2); })), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Search().Handle(new SearchSalesReceiptsQuery(Filter(f => f.ToTime = TimeSpan.FromHours(25))), default));
        await Assert.ThrowsAsync<BadRequestException>(() => Search().Handle(new SearchSalesReceiptsQuery(Filter(f => f.FromTime = TimeSpan.FromHours(-1))), default));   // one end alone is checked too
        await Assert.ThrowsAsync<BadRequestException>(() => Search().Handle(new SearchSalesReceiptsQuery(Filter(f => f.FromTime = TimeSpan.FromHours(24))), default));
        await _analytics.DidNotReceiveWithAnyArgs().SearchReceiptsAsync(default, default!, default);
    }

    [Fact]
    public async Task A_receipt_search_accepts_a_range_past_midnight_and_keeps_paging_within_bounds()
    {
        var expected = new SalesReceiptsResponse { Total = 3 };
        _analytics.SearchReceiptsAsync(7, Arg.Any<SalesReceiptFilter>(), Arg.Any<CancellationToken>()).Returns(expected);

        var f = Filter(x => { x.FromTime = TimeSpan.FromHours(22); x.ToTime = TimeSpan.FromHours(2); x.MinAmount = 5; x.MaxAmount = 5; x.Page = -3; x.PageSize = 5000; });
        Assert.Same(expected, await Search().Handle(new SearchSalesReceiptsQuery(f), default));
        Assert.Equal((1, 200), (f.Page, f.PageSize));

        var g = Filter(x => { x.ToTime = TimeSpan.FromHours(24); x.PageSize = 0; });          // 24:00 is a valid end of day
        await Search().Handle(new SearchSalesReceiptsQuery(g), default);
        Assert.Equal(1, g.PageSize);
    }

    // ---- SalesReportMath ----

    [Fact]
    public void Change_is_the_percent_against_the_earlier_value_and_unknown_without_one()
    {
        Assert.Equal(50m, SalesReportMath.Change(150, 100));
        Assert.Equal(-25m, SalesReportMath.Change(75, 100));
        Assert.Equal(50m, SalesReportMath.Change(-50, -100));            // a loss that halved is an improvement of 50%
        Assert.Null(SalesReportMath.Change(10, 0));
        Assert.Equal(33.3m, SalesReportMath.Change(4, 3));
    }

    [Fact]
    public void Percent_is_a_share_of_the_whole_rounded_to_one_decimal()
    {
        Assert.Equal(25m, SalesReportMath.Percent(25, 100));
        Assert.Equal(33.3m, SalesReportMath.Percent(1, 3));
        Assert.Equal(0m, SalesReportMath.Percent(5, 0));
        Assert.Equal(0m, SalesReportMath.Percent(5, -10));
    }

    [Fact]
    public void Waiter_status_and_table_heat_follow_their_thresholds()
    {
        Assert.Equal("Leader", SalesReportMath.WaiterStatus(1, 0, 100));
        Assert.Equal("Rising", SalesReportMath.WaiterStatus(2, 101, 100));
        Assert.Equal("Active", SalesReportMath.WaiterStatus(2, 100, 100));

        Assert.Equal("Empty", SalesReportMath.Heat(0, 100));
        Assert.Equal("Empty", SalesReportMath.Heat(10, 0));
        Assert.Equal("High", SalesReportMath.Heat(50, 100));
        Assert.Equal("Medium", SalesReportMath.Heat(49.99m, 100));
        Assert.Equal("Medium", SalesReportMath.Heat(25, 100));
        Assert.Equal("Low", SalesReportMath.Heat(24.99m, 100));
    }

    private static DateTime Local(int y, int m, int d, int h = 0) => BusinessTime.ToUtc(new DateTime(y, m, d, h, 0, 0));

    [Fact]
    public void A_finished_period_is_compared_with_the_same_length_just_before_it()
    {
        var from = Local(2026, 3, 10);
        var to = Local(2026, 3, 17);                       // a week, not starting on the 1st
        var now = Local(2026, 4, 1);

        var (pf, pt) = SalesReportMath.PreviousWindow(from, to, now);

        Assert.Equal((Local(2026, 3, 3), Local(2026, 3, 10)), (pf, pt));
    }

    [Fact]
    public void A_running_period_is_compared_only_up_to_the_same_point_of_the_earlier_one()
    {
        var from = Local(2026, 3, 10);
        var to = Local(2026, 3, 17);
        var now = Local(2026, 3, 13);                      // three days in

        var (pf, pt) = SalesReportMath.PreviousWindow(from, to, now);

        Assert.Equal((Local(2026, 3, 3), Local(2026, 3, 6)), (pf, pt));
    }

    [Fact]
    public void A_month_starting_on_the_first_is_compared_with_the_calendar_month_before_it()
    {
        var from = Local(2026, 3, 1);
        var to = Local(2026, 4, 1);

        var finished = SalesReportMath.PreviousWindow(from, to, Local(2026, 5, 1));
        Assert.Equal((Local(2026, 2, 1), Local(2026, 3, 1)), finished);

        var running = SalesReportMath.PreviousWindow(from, to, Local(2026, 3, 11));
        Assert.Equal((Local(2026, 2, 1), Local(2026, 2, 11)), running);
    }

    [Fact]
    public void A_single_day_starting_on_the_first_is_not_treated_as_a_month()
    {
        var from = Local(2026, 3, 1);
        var to = Local(2026, 3, 2);

        var (pf, pt) = SalesReportMath.PreviousWindow(from, to, Local(2026, 4, 1));

        Assert.Equal((Local(2026, 2, 28), Local(2026, 3, 1)), (pf, pt));
    }

    [Fact]
    public void Days_lists_each_business_day_up_to_the_end_or_today()
    {
        var from = Local(2026, 3, 1);
        var to = Local(2026, 3, 4);

        var all = SalesReportMath.Days(from, to, Local(2026, 3, 20), TimeSpan.Zero);
        Assert.Equal(new[] { new DateTime(2026, 3, 1), new DateTime(2026, 3, 2), new DateTime(2026, 3, 3) }, all);

        var running = SalesReportMath.Days(from, to, Local(2026, 3, 2, 12), TimeSpan.Zero);      // still running: until today
        Assert.Equal(new[] { new DateTime(2026, 3, 1), new DateTime(2026, 3, 2) }, running);

        Assert.Empty(SalesReportMath.Days(from, to, from, TimeSpan.Zero));                         // not started yet
    }

    [Fact]
    public void A_business_day_that_starts_at_six_puts_the_small_hours_on_the_previous_day()
    {
        var sixAm = TimeSpan.FromHours(6);

        Assert.Equal(new DateTime(2026, 3, 1), SalesReportMath.BusinessDay(Local(2026, 3, 2, 3), sixAm));      // 03:00 still belongs to the 1st
        Assert.Equal(new DateTime(2026, 3, 2), SalesReportMath.BusinessDay(Local(2026, 3, 2, 6), sixAm));
    }

    [Fact]
    public void The_day_list_is_capped_for_an_absurdly_long_period()
    {
        var days = SalesReportMath.Days(Local(2020, 1, 1), Local(2026, 1, 1), Local(2026, 1, 1), TimeSpan.Zero);

        Assert.Equal(400, days.Count);
    }
}
