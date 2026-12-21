using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reservations.Dtos;
using Domain.Enums;
using MediatR;

namespace Application.Reservations.Commands.ChangeStatus;

public class ChangeReservationStatusCommandHandler
    : IRequestHandler<ChangeReservationStatusCommand, ReservationResponse>
{
    private readonly IReservationRepository _repo;
    private readonly ICurrentUserService _currentUser;

    public ChangeReservationStatusCommandHandler(IReservationRepository repo, ICurrentUserService currentUser)
    {
        _repo = repo;
        _currentUser = currentUser;
    }

    public async Task<ReservationResponse> Handle(ChangeReservationStatusCommand request, CancellationToken cancellationToken)
    {
        var action = request.Action.ToLower();

        var requiredPermission = action == "cancel"
            ? Domain.Constants.AppPermissions.ReservationCancel
            : Domain.Constants.AppPermissions.ReservationConfirm;
        if (!_currentUser.HasPermission(requiredPermission))
            throw new BadRequestException("Bu əməliyyat üçün icazəniz yoxdur.");

        var r = await _repo.GetByIdAsync(request.Id, _currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Rezervasiya tapılmadı.");

        // A finished reservation stays finished: Completed is final; a Cancelled or NoShow one can only be
        // brought back by confirming it again (the guest called, or "cancel" was pressed by mistake).
        if (r.Status == ReservationStatus.Completed)
            throw new BadRequestException("Bitmiş rezervasiyanın statusunu dəyişmək olmaz.");
        if (r.Status is ReservationStatus.Cancelled or ReservationStatus.NoShow && action != "confirm")
            throw new BadRequestException("Ləğv olunmuş və ya gəlməyən rezervasiyanı yalnız yenidən təsdiq etmək olar.");

        r.Status = action switch
        {
            "confirm" => ReservationStatus.Confirmed,
            "seat"    => ReservationStatus.Seated,
            "complete"=> ReservationStatus.Completed,
            "cancel"  => ReservationStatus.Cancelled,
            "noshow"  => ReservationStatus.NoShow,
            _ => throw new BadRequestException($"Naməlum əməliyyat: {request.Action}"),
        };

        if (action == "confirm")
        {
            r.ConfirmedByUserId = _currentUser.UserId;
            r.ConfirmedAt = DateTime.UtcNow;
        }

        _repo.Update(r);
        await _repo.SaveChangesAsync(cancellationToken);
        return ReservationMapper.ToResponse(r);
    }
}
