using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Counterparty.Dtos;
using Application.Counterparty.Dtos.Response;
using Application.Counterparty.Queries;
using Application.Counterparty.Queries.GetCounterpartyCards;
using Application.CounterpartyCategory.Commands;
using Application.CounterpartyCategory.Dtos;
using Application.CounterpartyCategory.Queries;
using Domain.Constants;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;
using Party = Domain.Entities.Counterparty;
using PartyCategory = Domain.Entities.CounterpartyCategory;

namespace Tests;

public class CounterpartyQueriesAndCategoriesTests
{
    private readonly ICounterpartyRepository _parties = Substitute.For<ICounterpartyRepository>();
    private readonly ICounterpartyCategoryRepository _categories = Substitute.For<ICounterpartyCategoryRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public CounterpartyQueriesAndCategoriesTests() => _user.CompanyId.Returns(1);

    private static Party P(int id, string name, bool active = true, bool bank = false) =>
        new() { Id = id, CompanyId = 1, Name = name, IsActive = active, IsBank = bank, CategoryId = 1, Category = new PartyCategory { Id = 1, Name = "Təchizatçı" } };

    [Fact]
    public async Task The_counterparty_list_shows_active_ones_by_default_and_passive_or_all_on_request()
    {
        _parties.GetAllByCompanyAsync(1, Arg.Any<CancellationToken>()).Returns(new List<Party> { P(1, "A"), P(2, "B", active: false), P(3, "C") });
        var h = new GetAllCounterpartiesQueryHandler(_parties, _user);

        Assert.Equal(new[] { 1, 3 }, (await h.Handle(new GetAllCounterpartiesQuery(), default)).Select(x => x.Id));
        Assert.Equal(new[] { 1, 3 }, (await h.Handle(new GetAllCounterpartiesQuery(" Active "), default)).Select(x => x.Id));
        Assert.Equal(new[] { 2 }, (await h.Handle(new GetAllCounterpartiesQuery("passive"), default)).Select(x => x.Id));
        Assert.Equal(new[] { 2 }, (await h.Handle(new GetAllCounterpartiesQuery("INACTIVE"), default)).Select(x => x.Id));
        Assert.Equal(3, (await h.Handle(new GetAllCounterpartiesQuery("all"), default)).Count);
        Assert.Equal(2, (await h.Handle(new GetAllCounterpartiesQuery("whatever"), default)).Count);   // unknown word → the default view
    }

    [Fact]
    public async Task Payment_banks_are_the_active_counterparties_marked_as_banks()
    {
        _parties.GetAllByCompanyAsync(1, Arg.Any<CancellationToken>())
            .Returns(new List<Party> { P(1, "Kapital", bank: true), P(2, "Old bank", active: false, bank: true), P(3, "Supplier"), P(4, "ABB", bank: true) });

        var r = await new GetPaymentBanksQueryHandler(_parties, _user).Handle(new GetPaymentBanksQuery(), default);

        Assert.Equal(new[] { "Kapital", "ABB" }, r.Select(x => x.Name));
    }

    [Fact]
    public async Task The_debt_history_shows_each_entry_with_its_order_number_and_the_cards_come_from_the_repository()
    {
        var at = new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc);
        _parties.GetDebtEntriesAsync(7, 1, Arg.Any<CancellationToken>()).Returns(new List<CounterpartyDebtEntry>
        {
            new() { Id = 1, CounterpartyId = 7, Type = CounterpartyDebtEntryType.Added, Amount = 50m, BalanceAfter = 50m, Note = "manual", CreatedAtUtc = at },
            new() { Id = 2, CounterpartyId = 7, Type = CounterpartyDebtEntryType.Added, Amount = 20m, BalanceAfter = 70m, OrderId = 9, Order = new Order { Id = 9, OrderNumber = "ORD-9" } },
        });

        var r = await new GetCounterpartyDebtHistoryQueryHandler(_parties, _user).Handle(new GetCounterpartyDebtHistoryQuery(7), default);

        Assert.Equal(("Added", 50m, 50m, "manual", null, at), (r[0].Type, r[0].Amount, r[0].BalanceAfter, r[0].Note, r[0].OrderNumber, r[0].CreatedAtUtc));
        Assert.Equal(("ORD-9", 9, 70m), (r[1].OrderNumber, r[1].OrderId, r[1].BalanceAfter));

        var cards = new CounterpartyCards(5, 4, 2, 1, 130m);
        _parties.GetCardsAsync(1, Arg.Any<CancellationToken>()).Returns(cards);
        Assert.Equal(cards, await new GetCounterpartyCardsQueryHandler(_parties, _user).Handle(new GetCounterpartyCardsQuery(), default));
    }

    // ---- categories ----

    private static PartyCategory Cat(int id, string name, bool active = true) => new() { Id = id, CompanyId = 1, Name = name, IsActive = active };

    [Fact]
    public async Task Categories_are_fixed_so_a_new_one_cannot_be_added_and_the_list_shows_the_companys_own()
    {
        await Assert.ThrowsAnyAsync<Exception>(() =>
            new CreateCounterpartyCategoryCommandHandler().Handle(new CreateCounterpartyCategoryCommand(new CreateCounterpartyCategoryRequest { Name = "New" }), default));

        _categories.GetAllByCompanyAsync(1, Arg.Any<CancellationToken>()).Returns(new List<PartyCategory> { Cat(1, "Bank"), Cat(2, "Custom", active: false) });
        var r = await new GetAllCounterpartyCategoriesQueryHandler(_categories, _user).Handle(new GetAllCounterpartyCategoriesQuery(), default);
        Assert.Equal(("Custom", false), (r[1].Name, r[1].IsActive));
    }

    private UpdateCounterpartyCategoryCommandHandler Update() => new(_categories, _user);

    [Fact]
    public async Task A_custom_category_can_be_renamed_and_deactivated_but_not_to_a_taken_name()
    {
        var c = Cat(5, "Custom");
        _categories.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(c);
        _categories.ExistsByNameAsync(1, "Taken", 5, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(new UpdateCounterpartyCategoryCommand(new UpdateCounterpartyCategoryRequest { Id = 5, Name = "Taken" }), default));
        Assert.Equal("Custom", c.Name);

        var r = await Update().Handle(new UpdateCounterpartyCategoryCommand(new UpdateCounterpartyCategoryRequest { Id = 5, Name = "  Renamed ", IsActive = false }), default);

        Assert.Equal(("Renamed", false), (c.Name, c.IsActive));
        Assert.Equal("Renamed", r.Name);
        await _categories.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_fixed_or_missing_category_cannot_be_changed()
    {
        _categories.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(Cat(1, CounterpartyCategoryNames.Bank));

        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(new UpdateCounterpartyCategoryCommand(new UpdateCounterpartyCategoryRequest { Id = 1, Name = "Other" }), default));
        await Assert.ThrowsAnyAsync<Exception>(() => Update().Handle(new UpdateCounterpartyCategoryCommand(new UpdateCounterpartyCategoryRequest { Id = 99, Name = "Other" }), default));
        await _categories.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private DeleteCounterpartyCategoryCommandHandler Delete() => new(_categories, _parties, _user);

    [Fact]
    public async Task Only_an_unused_custom_category_can_be_deleted()
    {
        _categories.GetByIdAsync(1, 1, Arg.Any<CancellationToken>()).Returns(Cat(1, CounterpartyCategoryNames.Supplier));
        _categories.GetByIdAsync(2, 1, Arg.Any<CancellationToken>()).Returns(Cat(2, "Used"));
        _categories.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(Cat(3, "Free"));
        _parties.ExistsByCategoryIdAsync(2, Arg.Any<CancellationToken>()).Returns(true);

        await Assert.ThrowsAnyAsync<Exception>(() => Delete().Handle(new DeleteCounterpartyCategoryCommand(1), default));    // fixed
        await Assert.ThrowsAnyAsync<Exception>(() => Delete().Handle(new DeleteCounterpartyCategoryCommand(2), default));    // in use
        await Assert.ThrowsAnyAsync<Exception>(() => Delete().Handle(new DeleteCounterpartyCategoryCommand(99), default));   // missing
        _categories.DidNotReceiveWithAnyArgs().Delete(default!);

        await Delete().Handle(new DeleteCounterpartyCategoryCommand(3), default);
        _categories.Received(1).Delete(Arg.Is<PartyCategory>(x => x.Id == 3));
        await _categories.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
