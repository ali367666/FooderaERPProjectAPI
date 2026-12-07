using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Finance;
using Application.Finance.Dtos;
using Application.Finance.Queries.GetFinanceReport;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class FinanceReportTests
{
    private readonly IFinanceRepository _repo = Substitute.For<IFinanceRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly List<FinanceEntry> _manual = new();
    private readonly List<FinanceSourceLine> _auto = new();

    public FinanceReportTests()
    {
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        _repo.GetEntriesAsync(1, Arg.Any<int?>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<FinanceEntryType?>(), Arg.Any<CancellationToken>())
            .Returns(_ => _manual.ToList());
        _repo.GetAutomaticLinesAsync(1, Arg.Any<int?>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(_ => _auto.ToList());
        Handler = new GetFinanceReportQueryHandler(_repo, _settings, user);
    }

    private GetFinanceReportQueryHandler Handler { get; }

    private Task<FinanceReportResponse> Run(FinanceGranularity g, DateTime date, int? restaurantId = null)
        => Handler.Handle(new GetFinanceReportQuery(new FinanceReportRequest { Granularity = g, Date = date, RestaurantId = restaurantId }), default);

    private static FinanceEntry Entry(int id, DateTime day, FinanceEntryType type, string name, decimal amount, string? note = null)
        => new() { Id = id, CompanyId = 1, EntryDate = day, Type = type, Name = name, Amount = amount, Note = note };

    private static FinanceSourceLine Auto(DateTime localAt, FinanceEntryType type, string name, decimal amount, string source = "Sales")
        => new(BusinessTime.ToUtc(localAt), type, name, amount, source);

    [Fact]
    public async Task A_month_covers_the_whole_month_with_a_bucket_per_day()
    {
        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 17));

        Assert.Equal(new DateTime(2026, 3, 1), r.FromDate);
        Assert.Equal(new DateTime(2026, 3, 31), r.ToDate);
        Assert.Equal(31, r.Buckets.Count);
        Assert.Equal("01.03", r.Buckets[0].Label);
        Assert.Empty(r.Days);
        Assert.Equal(0, r.ProfitMarginPercent);
    }

    [Fact]
    public async Task A_week_runs_monday_to_sunday()
    {
        var r = await Run(FinanceGranularity.Week, new DateTime(2026, 3, 15)); // a Sunday
        Assert.Equal(new DateTime(2026, 3, 9), r.FromDate);
        Assert.Equal(new DateTime(2026, 3, 15), r.ToDate);
        Assert.Equal(7, r.Buckets.Count);
    }

    [Fact]
    public async Task A_year_has_a_bucket_per_month()
    {
        var r = await Run(FinanceGranularity.Year, new DateTime(2026, 7, 4));
        Assert.Equal(new DateTime(2026, 1, 1), r.FromDate);
        Assert.Equal(new DateTime(2026, 12, 31), r.ToDate);
        Assert.Equal(12, r.Buckets.Count);
        Assert.Equal(new DateTime(2026, 2, 28), r.Buckets[1].ToDate);
    }

    [Fact]
    public async Task Manual_and_automatic_money_add_up_to_income_expense_and_profit()
    {
        _manual.Add(Entry(1, new DateTime(2026, 3, 10), FinanceEntryType.Expense, "İcarə", 300, "mart"));
        _manual.Add(Entry(2, new DateTime(2026, 3, 10), FinanceEntryType.Income, "Digər", 50));
        _auto.Add(Auto(new DateTime(2026, 3, 10, 14, 0, 0), FinanceEntryType.Income, "Satış", 400));
        _auto.Add(Auto(new DateTime(2026, 3, 10, 20, 0, 0), FinanceEntryType.Income, "Satış", 100));

        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1));

        Assert.Equal(550, r.TotalIncome);
        Assert.Equal(300, r.TotalExpense);
        Assert.Equal(250, r.Profit);
        Assert.Equal(45.45m, r.ProfitMarginPercent);
        var day = Assert.Single(r.Days);
        Assert.Equal(new DateTime(2026, 3, 10), day.Date);
        Assert.Equal(250, day.Profit);
        // automatic lines of one name are totalled into one line, manual ones stay separate and editable
        Assert.Equal(2, day.IncomeLines.Count);
        Assert.Equal(500, day.IncomeLines[0].Amount);
        Assert.Null(day.IncomeLines[0].EntryId);
        Assert.Equal(2, day.IncomeLines[1].EntryId);
        Assert.Equal("mart", day.ExpenseLines.Single().Note);
        Assert.Equal(250, r.Buckets[9].Profit);
    }

    [Fact]
    public async Task Night_sales_before_the_day_start_belong_to_the_previous_business_day()
    {
        _auto.Add(Auto(new DateTime(2026, 3, 11, 2, 0, 0), FinanceEntryType.Income, "Satış", 80));

        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1));

        Assert.Equal(new DateTime(2026, 3, 10), Assert.Single(r.Days).Date);
    }

    [Fact]
    public async Task A_company_working_by_the_calendar_day_has_no_cut_off()
    {
        _settings.GetByCompanyIdAsync(1, Arg.Any<CancellationToken>()).Returns(new CompanySettings { CompanyId = 1, OpeningTime = TimeSpan.FromHours(9) });
        _auto.Add(Auto(new DateTime(2026, 3, 11, 2, 0, 0), FinanceEntryType.Income, "Satış", 80));

        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1));

        Assert.Equal(new DateTime(2026, 3, 11), Assert.Single(r.Days).Date);
    }

    [Fact]
    public async Task Rows_outside_the_period_are_left_out()
    {
        _manual.Add(Entry(1, new DateTime(2026, 4, 2), FinanceEntryType.Income, "Digər", 10));
        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1));
        Assert.Empty(r.Days);
        Assert.Equal(0, r.TotalIncome);
    }

    [Fact]
    public async Task Names_are_totalled_ignoring_case_and_ordered_by_size()
    {
        _manual.Add(Entry(1, new DateTime(2026, 3, 1), FinanceEntryType.Expense, "Rent", 100));
        _manual.Add(Entry(2, new DateTime(2026, 3, 2), FinanceEntryType.Expense, "rent", 50));
        _manual.Add(Entry(3, new DateTime(2026, 3, 3), FinanceEntryType.Expense, "Elektrik", 400));

        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1));

        Assert.Equal("Elektrik", r.ExpenseByName[0].Name);
        Assert.Equal(150, r.ExpenseByName[1].Total);
        Assert.Equal(2, r.ExpenseByName[1].Count);
    }

    [Fact]
    public async Task Names_with_a_dotted_or_dotless_i_are_one_name_in_any_culture()
    {
        _manual.Add(Entry(1, new DateTime(2026, 3, 1), FinanceEntryType.Expense, "İcarə", 100));
        _manual.Add(Entry(2, new DateTime(2026, 3, 2), FinanceEntryType.Expense, "icarə", 50));
        _manual.Add(Entry(3, new DateTime(2026, 3, 3), FinanceEntryType.Expense, " ICARƏ ", 25));

        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1));

        var total = Assert.Single(r.ExpenseByName);
        Assert.Equal("İcarə", total.Name);
        Assert.Equal(175, total.Total);
        Assert.Equal(3, total.Count);
    }

    [Fact]
    public async Task A_branch_filter_is_passed_on_and_zero_means_the_whole_company()
    {
        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1), restaurantId: 7);
        Assert.Equal(7, r.RestaurantId);
        await _repo.Received(1).GetEntriesAsync(1, 7, Arg.Any<DateTime>(), Arg.Any<DateTime>(), null, Arg.Any<CancellationToken>());

        var all = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1), restaurantId: 0);
        Assert.Null(all.RestaurantId);
    }

    [Fact]
    public async Task The_csv_has_a_bom_totals_and_safe_cells()
    {
        _manual.Add(Entry(1, new DateTime(2026, 3, 10), FinanceEntryType.Expense, "=SUM(A1)", 12.5m, "a;b"));
        _manual.Add(Entry(2, new DateTime(2026, 3, 10), FinanceEntryType.Income, "Satış", 100));
        var r = await Run(FinanceGranularity.Month, new DateTime(2026, 3, 1));

        var bytes = FinanceReportCsv.Build(r);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        var text = System.Text.Encoding.UTF8.GetString(bytes);
        Assert.Contains("Ümumi gəlir;100.00", text);
        Assert.Contains("Mənfəət;87.50", text);
        Assert.Contains("2026-03-10;Xərc;'=SUM(A1);12.50;\"a;b\"", text);
    }
}
