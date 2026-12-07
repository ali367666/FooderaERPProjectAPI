using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Finance.Commands.CreateFinanceEntry;
using Application.Finance.Commands.DeleteFinanceEntry;
using Application.Finance.Commands.UpdateFinanceEntry;
using Application.Finance.Dtos;
using Domain.Entities;
using Domain.Enums;
using NSubstitute;
using Xunit;

namespace Tests;

public class FinanceEntryTests
{
    private static ICurrentUserService User()
    {
        var user = Substitute.For<ICurrentUserService>();
        user.CompanyId.Returns(1);
        user.UserId.Returns(5);
        return user;
    }

    private static FinanceEntryType AnyType => Enum.GetValues<FinanceEntryType>().First();

    private static SaveFinanceEntryRequest Req(string name = " Rent ", decimal amount = 100m, int? restaurantId = null) => new()
    {
        Name = name, Amount = amount, Type = AnyType, RestaurantId = restaurantId,
        EntryDate = new DateTime(2026, 12, 4, 15, 30, 0), Note = "  note  "
    };

    [Fact]
    public async Task A_new_entry_is_saved_for_the_callers_company_trimmed_and_dated_to_the_day()
    {
        var repo = Substitute.For<IFinanceRepository>();

        var response = await new CreateFinanceEntryCommandHandler(repo, User()).Handle(new CreateFinanceEntryCommand(Req()), default);

        await repo.Received(1).AddAsync(
            Arg.Is<FinanceEntry>(e => e.CompanyId == 1 && e.CreatedByUserId == 5 && e.Name == "Rent" && e.Amount == 100m
                                      && e.EntryDate == new DateTime(2026, 12, 4) && e.Note == "note"),
            Arg.Any<CancellationToken>());
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal("Rent", response.Name);
    }

    [Theory]
    [InlineData("", 10)]
    [InlineData("   ", 10)]
    [InlineData("Rent", 0)]
    [InlineData("Rent", -5)]
    public async Task A_blank_name_or_a_non_positive_amount_is_refused(string name, double amount)
    {
        var repo = Substitute.For<IFinanceRepository>();

        await Assert.ThrowsAsync<BadRequestException>(() =>
            new CreateFinanceEntryCommandHandler(repo, User()).Handle(new CreateFinanceEntryCommand(Req(name, (decimal)amount)), default));
        await repo.DidNotReceive().AddAsync(Arg.Any<FinanceEntry>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_unknown_type_is_refused()
    {
        var request = Req();
        request.Type = (FinanceEntryType)999;
        await Assert.ThrowsAsync<BadRequestException>(() =>
            new CreateFinanceEntryCommandHandler(Substitute.For<IFinanceRepository>(), User()).Handle(new CreateFinanceEntryCommand(request), default));
    }

    [Fact]
    public async Task A_zero_branch_id_means_company_wide()
    {
        var repo = Substitute.For<IFinanceRepository>();
        await new CreateFinanceEntryCommandHandler(repo, User()).Handle(new CreateFinanceEntryCommand(Req(restaurantId: 0)), default);
        await repo.Received(1).AddAsync(Arg.Is<FinanceEntry>(e => e.RestaurantId == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Updating_changes_the_entry_and_stamps_who_and_when()
    {
        var entry = new FinanceEntry { Id = 3, CompanyId = 1, Name = "Old", Amount = 1m };
        var repo = Substitute.For<IFinanceRepository>();
        repo.GetByIdAsync(1, 3, Arg.Any<CancellationToken>()).Returns(entry);

        await new UpdateFinanceEntryCommandHandler(repo, User()).Handle(new UpdateFinanceEntryCommand(3, Req("New", 250m)), default);

        Assert.Equal("New", entry.Name);
        Assert.Equal(250m, entry.Amount);
        Assert.Equal(5, entry.LastModifiedByUserId);
        Assert.NotNull(entry.LastModifiedAtUtc);
    }

    [Fact]
    public async Task An_entry_that_is_not_found_in_the_callers_company_cannot_be_updated_or_deleted()
    {
        var repo = Substitute.For<IFinanceRepository>();
        repo.GetByIdAsync(1, 3, Arg.Any<CancellationToken>()).Returns((FinanceEntry?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => new UpdateFinanceEntryCommandHandler(repo, User()).Handle(new UpdateFinanceEntryCommand(3, Req()), default));
        await Assert.ThrowsAsync<NotFoundException>(() => new DeleteFinanceEntryCommandHandler(repo, User()).Handle(new DeleteFinanceEntryCommand(3), default));
        repo.DidNotReceive().Remove(Arg.Any<FinanceEntry>());
    }

    [Fact]
    public async Task Deleting_removes_the_entry()
    {
        var entry = new FinanceEntry { Id = 3, CompanyId = 1 };
        var repo = Substitute.For<IFinanceRepository>();
        repo.GetByIdAsync(1, 3, Arg.Any<CancellationToken>()).Returns(entry);

        await new DeleteFinanceEntryCommandHandler(repo, User()).Handle(new DeleteFinanceEntryCommand(3), default);

        repo.Received(1).Remove(entry);
        await repo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
