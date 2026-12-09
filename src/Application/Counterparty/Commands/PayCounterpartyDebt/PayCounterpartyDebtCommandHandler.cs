using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Counterparty.Dtos;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.Counterparty.Commands.PayCounterpartyDebt;

/// <summary>
/// A debt paid at the cash desk: the debt goes down, the change is kept in its history and the money goes into the
/// till. All three are written by one save, so they happen together or not at all.
/// </summary>
public class PayCounterpartyDebtCommandHandler : IRequestHandler<PayCounterpartyDebtCommand, CounterpartyResponse>
{
    private readonly ICounterpartyRepository _counterparties;
    private readonly ICashMovementRepository _movements;
    private readonly IRestaurantRepository _restaurants;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public PayCounterpartyDebtCommandHandler(
        ICounterpartyRepository counterparties,
        ICashMovementRepository movements,
        IRestaurantRepository restaurants,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService)
    {
        _counterparties = counterparties;
        _movements = movements;
        _restaurants = restaurants;
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<CounterpartyResponse> Handle(PayCounterpartyDebtCommand request, CancellationToken cancellationToken)
    {
        var amount = Math.Round(request.Request.Amount, 2, MidpointRounding.AwayFromZero);
        if (amount <= 0)
            throw new BadRequestException("Ödənilən məbləğ 0-dan böyük olmalıdır.");

        var restaurant = await _restaurants.GetByIdAsync(request.Request.RestaurantId, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            throw new NotFoundException("Filial tapılmadı.");

        // The branch decides the company, so the till and the debt can never belong to two different ones.
        var companyId = restaurant.CompanyId;
        var counterparty = await _counterparties.GetByIdAsync(request.Id, companyId, cancellationToken)
            ?? throw new NotFoundException("Konturagent tapılmadı.");

        if (amount > counterparty.CurrentDebtAmount)
            throw new BadRequestException($"Ödəniş borcdan çox ola bilməz. Cari borc: {counterparty.CurrentDebtAmount:0.00} ₼.");

        counterparty.CurrentDebtAmount -= amount;
        int? userId = _currentUserService.UserId > 0 ? _currentUserService.UserId : null;

        await _counterparties.AddDebtEntryAsync(new CounterpartyDebtEntry
        {
            CompanyId = companyId,
            CounterpartyId = counterparty.Id,
            Type = CounterpartyDebtEntryType.Adjusted,
            Amount = -amount,
            BalanceAfter = counterparty.CurrentDebtAmount,
            Note = "Kassa: borc ödənişi",
            CreatedByUserId = userId
        }, cancellationToken);

        await _movements.AddAsync(new Domain.Entities.CashMovement
        {
            CompanyId = companyId,
            RestaurantId = restaurant.Id,
            Type = CashMovementType.Deposit,
            Amount = amount,
            Reason = $"{counterparty.Name} borcunu ödədi",
            CreatedByUserId = userId,
            CreatedAtUtc = DateTime.UtcNow
        }, cancellationToken);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadRequestException("Bu müştərinin borcu eyni anda dəyişdi. Yenidən cəhd edin.");
        }

        return CreateCounterpartyCommandHandler.Map(counterparty);
    }
}
