using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reservations.Dtos;
using Domain.Entities;
using MediatR;

namespace Application.Reservations.Commands.Create;

public class CreateReservationCommandHandler
    : IRequestHandler<CreateReservationCommand, ReservationResponse>
{
    private readonly IReservationRepository _repo;
    private readonly IRestaurantTableRepository _tableRepo;
    private readonly ICurrentUserService _currentUser;

    public CreateReservationCommandHandler(
        IReservationRepository repo, IRestaurantTableRepository tableRepo, ICurrentUserService currentUser)
    {
        _repo = repo;
        _tableRepo = tableRepo;
        _currentUser = currentUser;
    }

    public async Task<ReservationResponse> Handle(
        CreateReservationCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Request;
        if (!TimeSpan.TryParse(dto.ReservationTime, out var time))
            throw new BadRequestException("Vaxt formatı yanlışdır. HH:mm formatında daxil edin.");

        var companyId = _currentUser.CompanyId;
        // the SuperAdmin acts in the branch's company even when no company is picked in the dashboard filter
        if (_currentUser.IsSuperAdmin)
            companyId = await _tableRepo.GetRestaurantCompanyIdAsync(dto.RestaurantId, cancellationToken) ?? companyId;

        var duration = dto.DurationMinutes > 0 ? dto.DurationMinutes : 90;
        if (!await _tableRepo.RestaurantExistsAsync(companyId, dto.RestaurantId, cancellationToken))
            throw new BadRequestException("Filial tapılmadı.");

        if (dto.TableId is int tableId)
        {
            var table = await _tableRepo.GetByIdAsync(tableId, companyId, cancellationToken);
            if (table is null || table.RestaurantId != dto.RestaurantId)
                throw new BadRequestException("Masa bu filial üçün tapılmadı.");

            var clash = await _repo.FindOverlappingAsync(
                companyId, tableId, dto.ReservationDate.Date + time, duration, null, cancellationToken);
            if (clash is not null)
                throw new BadRequestException(
                    $"Bu masa həmin vaxtda artıq rezerv olunub ({clash.ReservationTime:hh\\:mm}, {clash.GuestName}).");
        }

        var reservation = new Reservation
        {
            CompanyId = companyId,
            RestaurantId = dto.RestaurantId,
            TableId = dto.TableId,
            GuestName = dto.GuestName.Trim(),
            GuestPhone = dto.GuestPhone.Trim(),
            GuestEmail = dto.GuestEmail?.Trim(),
            GuestCount = dto.GuestCount,
            DepositAmount = dto.DepositAmount ?? 0,
            ReservationDate = dto.ReservationDate.Date,
            ReservationTime = time,
            DurationMinutes = duration,
            Note = dto.Note?.Trim(),
        };

        await _repo.AddAsync(reservation, cancellationToken);
        await _repo.SaveChangesAsync(cancellationToken);

        var created = await _repo.GetByIdAsync(reservation.Id, companyId, cancellationToken)
            ?? reservation;
        return ReservationMapper.ToResponse(created);
    }
}
