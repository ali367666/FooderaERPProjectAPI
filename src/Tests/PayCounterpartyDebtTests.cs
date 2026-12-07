using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Counterparty.Commands.PayCounterpartyDebt;
using Application.Counterparty.Dtos;
using Application.Counterparty.Dtos.Request;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace Tests;

public class PayCounterpartyDebtTests
{
    private readonly ICounterpartyRepository _counterparties = Substitute.For<ICounterpartyRepository>();
    private readonly ICashMovementRepository _movements = Substitute.For<ICashMovementRepository>();
    private readonly IRestaurantRepository _restaurants = Substitute.For<IRestaurantRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserService _user = Substitute.For<ICurrentUserService>();
    private readonly Counterparty _customer = new() { Id = 5, CompanyId = 1, Name = "Əli", CurrentDebtAmount = 100m };

    public PayCounterpartyDebtTests()
    {
        _user.CompanyId.Returns(1);
        _user.UserId.Returns(7);
        _restaurants.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 2, CompanyId = 1 });
        _restaurants.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(new Restaurant { Id = 3, CompanyId = 9 });
        _counterparties.GetByIdAsync(5, 1, Arg.Any<CancellationToken>()).Returns(_customer);
    }

    private Task<CounterpartyResponse> Pay(decimal amount, int restaurantId = 2)
        => new PayCounterpartyDebtCommandHandler(_counterparties, _movements, _restaurants, _unitOfWork, _user)
            .Handle(new PayCounterpartyDebtCommand(5, new PayCounterpartyDebtRequest { RestaurantId = restaurantId, Amount = amount }), default);

    [Fact]
    public async Task The_debt_its_history_and_the_till_are_written_by_one_save()
    {
        var result = await Pay(30m);

        Assert.Equal(70m, result.CurrentDebtAmount);
        await _counterparties.Received(1).AddDebtEntryAsync(
            Arg.Is<CounterpartyDebtEntry>(e => e.Amount == -30m && e.BalanceAfter == 70m && e.Type == CounterpartyDebtEntryType.Adjusted && e.CreatedByUserId == 7),
            Arg.Any<CancellationToken>());
        await _movements.Received(1).AddAsync(
            Arg.Is<CashMovement>(m => m.CompanyId == 1 && m.RestaurantId == 2 && m.Amount == 30m && m.Type == CashMovementType.Deposit),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _counterparties.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _movements.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(100.01)]
    public async Task Nothing_is_written_for_an_amount_that_is_not_part_of_the_debt(double amount)
    {
        await Assert.ThrowsAsync<BadRequestException>(() => Pay((decimal)amount));

        Assert.Equal(100m, _customer.CurrentDebtAmount);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_till_of_another_company_cannot_be_used()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => Pay(30m, restaurantId: 3));

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_debt_changed_at_the_same_moment_is_reported_not_overwritten()
    {
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException());

        await Assert.ThrowsAsync<BadRequestException>(() => Pay(30m));
    }
}
