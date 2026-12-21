using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Counterparty.Commands;
using Application.Counterparty.Dtos;
using Domain.Entities;
using NSubstitute;
using Xunit;

namespace Tests;

public class CounterpartyTests
{
    private readonly ICounterpartyRepository _repo = Substitute.For<ICounterpartyRepository>();
    private readonly ICounterpartyCategoryRepository _cats = Substitute.For<ICounterpartyCategoryRepository>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();

    public CounterpartyTests()
    {
        _user.CompanyId.Returns(1);
        _cats.GetByIdAsync(3, 1, Arg.Any<CancellationToken>()).Returns(new CounterpartyCategory { Id = 3, Name = "Təchizatçı" });
    }

    private Task<CounterpartyResponse> Create(string name = " Ali MMC ", string? phone = " 050 ", int cat = 3, bool active = true)
        => new CreateCounterpartyCommandHandler(_repo, _cats, _user)
            .Handle(new CreateCounterpartyCommand(new CreateCounterpartyRequest { Name = name, PhoneNumber = phone, CategoryId = cat, IsActive = active }), default);

    private Task<CounterpartyResponse> Update(string name = "Yeni", int id = 5, int cat = 3)
        => new UpdateCounterpartyCommandHandler(_repo, _cats, _user)
            .Handle(new UpdateCounterpartyCommand(new UpdateCounterpartyRequest { Id = id, Name = name, PhoneNumber = " ", CategoryId = cat, IsActive = false }), default);

    [Fact]
    public async Task Creating_trims_the_fields_starts_with_no_debt_and_belongs_to_the_company()
    {
        var r = await Create();

        await _repo.Received(1).AddAsync(
            Arg.Is<Counterparty>(c => c.CompanyId == 1 && c.Name == "Ali MMC" && c.PhoneNumber == "050" && c.CurrentDebtAmount == 0 && c.CategoryId == 3),
            Arg.Any<CancellationToken>());
        Assert.Equal("Ali MMC", r.Name);
        Assert.Equal("Təchizatçı", r.CategoryName);
    }

    [Fact]
    public async Task A_bank_name_cannot_be_used_for_a_counterparty()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Create("  paşa "));
        await _repo.DidNotReceive().AddAsync(Arg.Any<Counterparty>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_duplicate_name_or_unknown_category_is_refused()
    {
        _repo.ExistsByNameAsync(1, "Ali MMC", null, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAnyAsync<Exception>(() => Create());
        await Assert.ThrowsAnyAsync<Exception>(() => Create("Başqa", cat: 99));
        await _repo.DidNotReceive().AddAsync(Arg.Any<Counterparty>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_changes_the_fields_and_blank_phone_becomes_null()
    {
        var c = new Counterparty { Id = 5, CompanyId = 1, Name = "Köhnə", PhoneNumber = "1", CategoryId = 1, IsActive = true };
        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(c);

        var r = await Update();

        Assert.Equal("Yeni", c.Name);
        Assert.Null(c.PhoneNumber);
        Assert.False(c.IsActive);
        Assert.Equal(3, c.CategoryId);
        _repo.Received(1).Update(c);
        Assert.Equal("Təchizatçı", r.CategoryName);
    }

    [Fact]
    public async Task A_missing_counterparty_cannot_be_updated()
        => await Assert.ThrowsAnyAsync<Exception>(() => Update(id: 77));

    [Fact]
    public async Task A_bank_cannot_be_updated_or_renamed_to_a_bank()
    {
        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new Counterparty { Id = 5, CompanyId = 1, IsBank = true, Name = "ABB" });
        await Assert.ThrowsAnyAsync<Exception>(() => Update());

        _repo.GetByIdAsync(6, 1, Arg.Any<CancellationToken>()).Returns(new Counterparty { Id = 6, CompanyId = 1, Name = "X" });
        await Assert.ThrowsAnyAsync<Exception>(() => Update("Unibank", id: 6));
        _repo.DidNotReceive().Update(Arg.Any<Counterparty>());
    }

    [Fact]
    public async Task Updating_to_a_name_used_by_another_is_refused()
    {
        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(new Counterparty { Id = 5, CompanyId = 1, Name = "X" });
        _repo.ExistsByNameAsync(1, "Yeni", 5, Arg.Any<CancellationToken>()).Returns(true);
        await Assert.ThrowsAnyAsync<Exception>(() => Update());
    }

    [Fact]
    public async Task Deleting_removes_a_normal_counterparty_but_never_a_bank_or_missing_one()
    {
        var c = new Counterparty { Id = 5, CompanyId = 1, Name = "X" };
        var bank = new Counterparty { Id = 6, CompanyId = 1, Name = "ABB", IsBank = true };
        _repo.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(c);
        _repo.GetByIdAsync(6, 1, Arg.Any<CancellationToken>()).Returns(bank);
        var handler = new DeleteCounterpartyCommandHandler(_repo, _user);

        await handler.Handle(new DeleteCounterpartyCommand(5), default);
        _repo.Received(1).Delete(c);

        await Assert.ThrowsAnyAsync<Exception>(() => handler.Handle(new DeleteCounterpartyCommand(6), default));
        await Assert.ThrowsAnyAsync<Exception>(() => handler.Handle(new DeleteCounterpartyCommand(7), default));
        _repo.DidNotReceive().Delete(bank);
    }
}
