using Application.CashMovement.Commands;
using Application.CashMovement.Commands.CreateCashExpenseCategory;
using Application.CashMovement.Commands.DeleteCashExpenseCategory;
using Application.CashMovement.Dtos;
using Application.CashMovement.Dtos.Request;
using Application.CashMovement.Dtos.Response;
using Application.CashMovement.Models;
using Application.CashMovement.Queries.GetCashDeskSummary;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using AutoMapper;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class CashMovementTests
{
    private readonly ICashMovementRepository _movements = Substitute.For<ICashMovementRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly ICompanySettingsRepository _settings = Substitute.For<ICompanySettingsRepository>();
    private readonly IShiftRepository _shifts = Substitute.For<IShiftRepository>();
    private readonly ICashExpenseCategoryRepository _categories = Substitute.For<ICashExpenseCategoryRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public CashMovementTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(5);
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 2, CompanyId = 1 });
        _restaurants.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 3, CompanyId = 2 });
    }

    private Task<CashMovementResponse> Create(Action<CreateCashMovementRequest>? tweak = null)
    {
        var r = new CreateCashMovementRequest { RestaurantId = 2, Type = CashMovementType.Withdrawal, Amount = 25.5m, Reason = " Su ", Category = " Kommunal " };
        tweak?.Invoke(r);
        return new CreateCashMovementCommandHandler(_movements, _restaurants, _user).Handle(new CreateCashMovementCommand(r), default);
    }

    [Fact]
    public async Task A_movement_is_written_under_the_company_by_the_user_with_trimmed_text()
    {
        var r = await Create();

        await _movements.Received(1).AddAsync(
            Arg.Is<CashMovement>(m => m.CompanyId == 1 && m.RestaurantId == 2 && m.Amount == 25.5m && m.Type == CashMovementType.Withdrawal
                && m.Reason == "Su" && m.Category == "Kommunal" && m.CreatedByUserId == 5),
            Arg.Any<CancellationToken>());
        await _movements.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal(25.5m, r.Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task The_amount_must_be_positive(decimal amount)
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Create(r => r.Amount = amount));
        await _movements.DidNotReceive().AddAsync(Arg.Any<CashMovement>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_branch_of_another_company_or_a_missing_one_is_refused()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Create(r => r.RestaurantId = 3));
        await Assert.ThrowsAsync<NotFoundException>(() => Create(r => r.RestaurantId = 99));
        await _movements.DidNotReceive().AddAsync(Arg.Any<CashMovement>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://x/y.png")]
    [InlineData("/uploads/a.png")]
    [InlineData("not a url")]
    public async Task Only_a_web_address_is_accepted_as_an_attachment(string url)
        => await Assert.ThrowsAsync<BadRequestException>(() => Create(r => r.AttachmentUrl = url));

    [Fact]
    public async Task A_web_attachment_and_a_blank_category_are_accepted()
    {
        await Create(r => { r.AttachmentUrl = "https://files.example.com/a.png"; r.Category = "  "; });
        await _movements.Received(1).AddAsync(
            Arg.Is<CashMovement>(m => m.AttachmentUrl == "https://files.example.com/a.png" && m.Category == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Too_long_text_is_refused()
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Create(r => r.Category = new string('x', 101)));
        await Assert.ThrowsAsync<BadRequestException>(() => Create(r => r.AttachmentUrl = "https://x.az/" + new string('a', 500)));
    }

    // ---- expense categories ----

    private CreateCashExpenseCategoryCommandHandler CategoryCreator()
    {
        var mapper = Substitute.For<IMapper>();
        mapper.Map<CashExpenseCategoryResponse>(Arg.Any<object>()).Returns(c => new CashExpenseCategoryResponse(1, ((CashExpenseCategory)c[0]).Name));
        return new CreateCashExpenseCategoryCommandHandler(_categories, mapper, _user);
    }

    [Fact]
    public async Task An_expense_category_is_created_trimmed_for_the_company()
    {
        var r = await CategoryCreator().Handle(new CreateCashExpenseCategoryCommand(new SaveCashExpenseCategoryRequest { Name = " Kommunal " }), default);

        Assert.Equal("Kommunal", r.Name);
        await _categories.Received(1).AddAsync(Arg.Is<CashExpenseCategory>(c => c.CompanyId == 1 && c.Name == "Kommunal"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_blank_long_or_duplicate_category_name_is_refused()
    {
        var h = CategoryCreator();
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new CreateCashExpenseCategoryCommand(new SaveCashExpenseCategoryRequest { Name = "  " }), default));
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new CreateCashExpenseCategoryCommand(new SaveCashExpenseCategoryRequest { Name = new string('x', 101) }), default));

        _categories.NameExistsAsync(1, "Kommunal", Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAsync<BadRequestException>(() => h.Handle(new CreateCashExpenseCategoryCommand(new SaveCashExpenseCategoryRequest { Name = "Kommunal" }), default));
        await _categories.DidNotReceive().AddAsync(Arg.Any<CashExpenseCategory>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deleting_a_category_needs_one_of_the_callers_company()
    {
        var c = new CashExpenseCategory { Id = 4, CompanyId = 1 };
        _categories.GetByIdAsync(4, 1, Arg.Any<CancellationToken>()).Returns(c);
        var h = new DeleteCashExpenseCategoryCommandHandler(_categories, _user);

        await h.Handle(new DeleteCashExpenseCategoryCommand(4), default);
        _categories.Received(1).Remove(c);
        await Assert.ThrowsAsync<NotFoundException>(() => h.Handle(new DeleteCashExpenseCategoryCommand(5), default));
    }

    // ---- the till summary ----

    private GetCashDeskSummaryQueryHandler Summary() => new(_restaurants, _settings, _shifts, _movements, _user);

    [Fact]
    public async Task The_summary_adds_up_the_days_till_and_the_percentages()
    {
        _movements.GetTillTotalsAsync(1, 2, Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new TillTotals(Cash: 300, Card: 100, Credit: 50, Receipts: 12, Deposits: 40, Withdrawals: 15));

        var s = await Summary().Handle(new GetCashDeskSummaryQuery(2), default);

        Assert.Equal(300, s.CashSales);
        Assert.Equal(12, s.ReceiptCount);
        Assert.Equal(325, s.NetCashBalance);     // 300 + 40 - 15
        Assert.Equal(75m, s.CashPercent);
        Assert.Equal(25m, s.CardPercent);
        Assert.False(s.HasOpenShift);
        Assert.Null(s.CurrentDrawerBalance);
    }

    [Fact]
    public async Task With_an_open_shift_the_drawer_starts_from_its_opening_cash()
    {
        var opened = new DateTime(2026, 3, 10, 8, 0, 0, DateTimeKind.Utc);
        _shifts.GetOpenShiftAsync(1, 2, Arg.Any<CancellationToken>()).Returns(new Shift { OpenedAt = opened, OpeningCashAmount = 100 });
        _movements.GetTillTotalsAsync(1, 2, Arg.Is<DateTime>(d => d != opened), Arg.Any<CancellationToken>()).Returns(new TillTotals(0, 0, 0, 0, 0, 0));
        _movements.GetTillTotalsAsync(1, 2, opened, Arg.Any<CancellationToken>()).Returns(new TillTotals(200, 50, 0, 5, 30, 20));

        var s = await Summary().Handle(new GetCashDeskSummaryQuery(2), default);

        Assert.True(s.HasOpenShift);
        Assert.Equal(310m, s.CurrentDrawerBalance);   // 100 + 200 cash + 30 in - 20 out
    }

    [Fact]
    public async Task Without_sales_the_percentages_are_zero()
    {
        _movements.GetTillTotalsAsync(1, 2, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(new TillTotals(0, 0, 0, 0, 0, 0));
        var s = await Summary().Handle(new GetCashDeskSummaryQuery(2), default);
        Assert.Equal(0, s.CashPercent);
        Assert.Equal(0, s.CardPercent);
    }

    [Fact]
    public async Task The_summary_of_another_companys_or_a_missing_branch_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Summary().Handle(new GetCashDeskSummaryQuery(3), default));
        await Assert.ThrowsAsync<NotFoundException>(() => Summary().Handle(new GetCashDeskSummaryQuery(99), default));
    }
}
