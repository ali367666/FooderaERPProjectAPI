using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Finance.Dtos.Request;
using Application.Finance.Queries.GetFinanceEntries;
using Application.Pos.Queries.Search;
using Application.QrMenu.Dtos.Response;
using Application.QrMenu.Queries.GetQrMenuCards;
using Application.Search.Queries;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class GlobalSearchTests
{
    private readonly IMenuItemRepository _items = Substitute.For<IMenuItemRepository>();
    private readonly IMenuCategoryRepository _cats = Substitute.For<IMenuCategoryRepository>();
    private readonly IEmployeeRepository _emps = Substitute.For<IEmployeeRepository>();
    private readonly ICounterpartyRepository _cps = Substitute.For<ICounterpartyRepository>();
    private readonly IRestaurantRepository _rests = Substitute.For<IRestaurantRepository>();
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public GlobalSearchTests()
    {
        _user.CompanyId.Returns(1);
        _user.HasPermission(Arg.Any<string>()).Returns(true);
        _items.GetAllAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<MenuItem>());
        _cats.GetAllAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<MenuCategory>());
        _emps.GetAllAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<Employee>());
        _cps.GetAllByCompanyAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<Counterparty>());
        _rests.GetByCompanyIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<Restaurant>());
        _tables.GetAllAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<RestaurantTable>());
    }

    private Task<List<Application.Search.Dtos.GlobalSearchResult>> Search(string? term, int? companyId = null) =>
        new GlobalSearchQueryHandler(_items, _cats, _emps, _cps, _rests, _tables, _user)
            .Handle(new GlobalSearchQuery(term, companyId), default);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    public async Task A_blank_or_one_letter_term_finds_nothing_and_reads_nothing(string? term)
    {
        Assert.Empty(await Search(term));
        await _items.DidNotReceive().GetAllAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Azerbaijani_letters_are_folded_and_every_word_must_match()
    {
        _items.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<MenuItem>
        {
            new() { Name = "Qəhvə Latte", MenuCategory = new MenuCategory { Name = "İçki" } },
            new() { Name = "Qəhvə Mocha", MenuCategory = new MenuCategory { Name = "İçki" } }
        });
        var result = await Search("qehve latte");
        var hit = Assert.Single(result);
        Assert.Equal("Qəhvə Latte", hit.Title);
        Assert.Equal("İçki", hit.Subtitle);
    }

    [Fact]
    public async Task A_kind_without_view_permission_is_never_read()
    {
        _user.HasPermission(AppPermissions.EmployeeView).Returns(false);
        _emps.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Employee>
        {
            new() { FirstName = "Ali", LastName = "Veli" }
        });
        Assert.Empty(await Search("ali"));
        await _emps.DidNotReceive().GetAllAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Each_kind_is_capped_at_five_results()
    {
        _cats.GetAllAsync(1, Arg.Any<CancellationToken>())
            .Returns(Enumerable.Range(1, 9).Select(i => new MenuCategory { Name = $"Salat {i}" }).ToList());
        Assert.Equal(5, (await Search("salat")).Count);
    }

    [Fact]
    public async Task A_tenant_cannot_search_another_company_but_a_super_admin_can()
    {
        _user.IsSuperAdmin.Returns(false);
        await Search("salat", companyId: 9);
        await _cats.Received(1).GetAllAsync(1, Arg.Any<CancellationToken>());
        await _cats.DidNotReceive().GetAllAsync(9, Arg.Any<CancellationToken>());

        _user.IsSuperAdmin.Returns(true);
        await Search("salat", companyId: 9);
        await _cats.Received(1).GetAllAsync(9, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Inactive_counterparties_and_employees_are_labelled_with_position_and_department()
    {
        _cps.GetAllByCompanyAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Counterparty>
        {
            new() { Name = "Alma MMC", IsActive = false, Category = new CounterpartyCategory { Name = "Təchizatçı" } }
        });
        _emps.GetAllAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Employee>
        {
            new() { FirstName = "Alma", LastName = "Əliyeva", Position = new Position { Name = "Ofisiant" }, Department = new Department { Name = "Zal" } }
        });
        var result = await Search("alma");
        Assert.Equal("Təchizatçı · Passiv", result.Single(r => r.Kind == "Konturagent").Subtitle);
        Assert.Equal("Ofisiant · Zal", result.Single(r => r.Kind == "İşçi").Subtitle);
    }
}

public class PosSearchTests
{
    private readonly IRestaurantTableRepository _tables = Substitute.For<IRestaurantTableRepository>();
    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public PosSearchTests()
    {
        _user.CompanyId.Returns(1);
        _user.HasPermission(AppPermissions.PosChangeDepartment).Returns(true);
        _orders.GetActiveForTablesAsync(Arg.Any<int>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<Order>());
    }

    private Task<Application.Pos.Dtos.PosSearchResponse> Search(string? term, int? restaurantId = null) =>
        new SearchPosQueryHandler(_tables, _orders, _user).Handle(new SearchPosQuery { Term = term, RestaurantId = restaurantId }, default);

    private void Tables(params RestaurantTable[] tables) =>
        _tables.GetForSearchAsync(1, Arg.Any<int?>(), Arg.Any<CancellationToken>()).Returns(tables.ToList());

    private static RestaurantTable T(int id, string name, int? section = null, bool active = true, RestaurantTableType type = RestaurantTableType.Masa) =>
        new() { Id = id, RestaurantId = 1, Name = name, SectionId = section, Section = section is null ? null : new RestaurantSection { Name = "Teras" }, IsActive = active, Type = type };

    [Fact]
    public async Task Without_a_company_the_search_is_refused()
    {
        _user.CompanyId.Returns(0);
        await Assert.ThrowsAsync<BadRequestException>(() => Search("masa"));
    }

    [Fact]
    public async Task A_blank_term_returns_nothing()
    {
        var result = await Search("  ");
        Assert.Empty(result.Tables);
        Assert.Empty(result.Orders);
        await _tables.DidNotReceive().GetForSearchAsync(Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Tables_sort_naturally_and_inactive_ones_are_skipped()
    {
        Tables(T(1, "Masa 10"), T(2, "Masa 2"), T(3, "Masa 3", active: false));
        var result = await Search("masa");
        Assert.Equal(new[] { "Masa 2", "Masa 10" }, result.Tables.Select(t => t.Name));
    }

    [Fact]
    public async Task Without_the_department_permission_sectioned_tables_are_hidden()
    {
        _user.HasPermission(AppPermissions.PosChangeDepartment).Returns(false);
        Tables(T(1, "Masa 1"), T(2, "Masa 2", section: 5));
        Assert.Equal("Masa 1", Assert.Single((await Search("masa")).Tables).Name);
    }

    [Fact]
    public async Task A_table_matches_on_its_open_orders_details_and_shows_it()
    {
        Tables(T(1, "Masa 1"), T(2, "Masa 2"));
        _orders.GetActiveForTablesAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<Order>
        {
            new() { Id = 7, TableId = 1, OrderNumber = "N-77", Waiter = new Employee { FirstName = "Əli", LastName = "Vəliyev" } }
        });
        var result = await Search("eli");
        var table = Assert.Single(result.Tables);
        Assert.Equal(7, table.ActiveOrderId);
        Assert.True(table.IsOccupied);
        Assert.Equal("Əli Vəliyev", table.WaiterName);
        Assert.Equal(7, Assert.Single(result.Orders).Id);
    }

    [Fact]
    public async Task Delivery_orders_are_found_under_orders_only_never_as_tables()
    {
        Tables(T(1, "Çatdırılma", type: RestaurantTableType.Delivery));
        _orders.GetActiveForTablesAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<Order>
        {
            new() { Id = 8, TableId = 1, OrderNumber = "D-1", IsDelivery = true, DeliveryAddress = "Nizami küçəsi 5" }
        });
        var result = await Search("nizami");
        Assert.Empty(result.Tables);
        Assert.Equal("D-1", Assert.Single(result.Orders).OrderNumber);
    }

    [Fact]
    public async Task Orders_of_hidden_tables_are_not_returned()
    {
        Tables(T(1, "Masa 1", active: false));
        _orders.GetActiveForTablesAsync(1, Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(new List<Order>
        {
            new() { Id = 9, TableId = 1, OrderNumber = "X-1" }
        });
        Assert.Empty((await Search("x-1")).Orders);
    }

    [Fact]
    public async Task The_restaurant_filter_is_passed_only_when_positive()
    {
        Tables();
        await Search("masa", 0);
        await _tables.Received(1).GetForSearchAsync(1, null, Arg.Any<CancellationToken>());
        await Search("masa", 4);
        await _tables.Received(1).GetForSearchAsync(1, 4, Arg.Any<CancellationToken>());
    }
}

public class FinanceEntriesAndQrCardsTests
{
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public FinanceEntriesAndQrCardsTests() => _user.CompanyId.Returns(1);

    [Fact]
    public async Task An_end_date_before_the_start_is_refused()
    {
        var repo = Substitute.For<IFinanceRepository>();
        var handler = new GetFinanceEntriesQueryHandler(repo, _user);
        await Assert.ThrowsAsync<BadRequestException>(() => handler.Handle(
            new GetFinanceEntriesQuery(new GetFinanceEntriesRequest { From = new DateTime(2026, 2, 2), To = new DateTime(2026, 2, 1) }), default));
    }

    [Fact]
    public async Task The_window_covers_whole_days_and_a_zero_branch_means_all_branches()
    {
        var repo = Substitute.For<IFinanceRepository>();
        repo.GetEntriesAsync(Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<FinanceEntryType?>(), Arg.Any<CancellationToken>())
            .Returns(new List<FinanceEntry>
            {
                new() { Id = 1, Name = "Kirayə", Amount = 500, Type = FinanceEntryType.Expense, EntryDate = new DateTime(2026, 2, 1) }
            });

        var result = await new GetFinanceEntriesQueryHandler(repo, _user).Handle(new GetFinanceEntriesQuery(new GetFinanceEntriesRequest
        {
            From = new DateTime(2026, 2, 1, 13, 0, 0), To = new DateTime(2026, 2, 3, 9, 0, 0), RestaurantId = 0, Type = FinanceEntryType.Expense
        }), default);

        Assert.Equal("Kirayə", Assert.Single(result).Name);
        await repo.Received(1).GetEntriesAsync(1, null, new DateTime(2026, 2, 1), new DateTime(2026, 2, 4), FinanceEntryType.Expense, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_same_day_is_a_valid_one_day_window_for_one_branch()
    {
        var repo = Substitute.For<IFinanceRepository>();
        repo.GetEntriesAsync(Arg.Any<int>(), Arg.Any<int?>(), Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<FinanceEntryType?>(), Arg.Any<CancellationToken>())
            .Returns(new List<FinanceEntry>());
        await new GetFinanceEntriesQueryHandler(repo, _user).Handle(new GetFinanceEntriesQuery(new GetFinanceEntriesRequest
        {
            From = new DateTime(2026, 2, 1), To = new DateTime(2026, 2, 1), RestaurantId = 3
        }), default);
        await repo.Received(1).GetEntriesAsync(1, 3, new DateTime(2026, 2, 1), new DateTime(2026, 2, 2), null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_qr_cards_count_views_from_the_start_of_the_business_month()
    {
        var repo = Substitute.For<IQrMenuRepository>();
        var cards = new QrMenuCards(2, 30, 10);
        repo.GetCardsAsync(1, Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(cards);

        var result = await new GetQrMenuCardsQueryHandler(repo, _user).Handle(new GetQrMenuCardsQuery(), default);

        Assert.Equal(cards, result);
        var now = BusinessTime.Now;
        await repo.Received(1).GetCardsAsync(1, BusinessTime.ToUtc(new DateTime(now.Year, now.Month, 1)), Arg.Any<CancellationToken>());
    }
}
