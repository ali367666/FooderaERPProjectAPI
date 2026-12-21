using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reservations.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Reservations.Commands.Update;

public class UpdateReservationCommandHandler
    : IRequestHandler<UpdateReservationCommand, ReservationResponse>
{
    private readonly IReservationRepository _repo;
    private readonly IRestaurantTableRepository _tableRepo;
    private readonly ICurrentUserService _currentUser;

    public UpdateReservationCommandHandler(IReservationRepository repo, IRestaurantTableRepository tableRepo, ICurrentUserService currentUser)
    {
        _repo = repo;
        _tableRepo = tableRepo;
        _currentUser = currentUser;
    }

    public async Task<ReservationResponse> Handle(UpdateReservationCommand request, CancellationToken cancellationToken)
    {
        var r = await _repo.GetByIdAsync(request.Id, _currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Rezervasiya tapılmadı.");

        if (r.Status == ReservationStatus.Cancelled || r.Status == ReservationStatus.Completed)
            throw new BadRequestException("Ləğv edilmiş və ya tamamlanmış rezervasiyanı dəyişmək olmaz.");

        if (!TimeSpan.TryParse(request.Request.ReservationTime, out var time))
            throw new BadRequestException("Vaxt formatı yanlışdır.");

        var dto = request.Request;
        var duration = dto.DurationMinutes > 0 ? dto.DurationMinutes : 90;
        if (dto.TableId is int newTableId && newTableId != r.TableId)
        {
            var table = await _tableRepo.GetByIdAsync(newTableId, _currentUser.CompanyId, cancellationToken);
            if (table is null || table.RestaurantId != r.RestaurantId)
                throw new BadRequestException("Masa bu filial üçün tapılmadı.");
        }

        if (dto.TableId is int tableId && r.Status is ReservationStatus.Pending or ReservationStatus.Confirmed)
        {
            var clash = await _repo.FindOverlappingAsync(
                _currentUser.CompanyId, tableId, dto.ReservationDate.Date + time, duration, r.Id, cancellationToken);
            if (clash is not null)
                throw new BadRequestException(
                    $"Bu masa həmin vaxtda artıq rezerv olunub ({clash.ReservationTime:hh\\:mm}, {clash.GuestName}).");
        }

        r.TableId = dto.TableId;
        r.GuestName = dto.GuestName.Trim();
        r.GuestPhone = dto.GuestPhone.Trim();
        r.GuestEmail = dto.GuestEmail?.Trim();
        r.GuestCount = dto.GuestCount;
        r.DepositAmount = dto.DepositAmount ?? r.DepositAmount;
        r.ReservationDate = dto.ReservationDate.Date;
        r.ReservationTime = time;
        r.DurationMinutes = duration;
        r.Note = dto.Note?.Trim();

        _repo.Update(r);
        await _repo.SaveChangesAsync(cancellationToken);
        return ReservationMapper.ToResponse(r);
    }
}
