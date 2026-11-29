using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Cash.Commands.CloseStoreShift;

public class CloseStoreShiftCommandHandler : StoreCashHandlerBase, IRequestHandler<CloseStoreShiftCommand, StoreShiftReportResponse>
{
    public CloseStoreShiftCommandHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser)
        : base(repository, customers, currentUser)
    {
    }

    public async Task<StoreShiftReportResponse> Handle(CloseStoreShiftCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        var shift = await _repository.GetShiftAsync(command.ShiftId, companyId, ct)
            ?? throw new NotFoundException("Növbə tapılmadı.");
        if (shift.Status != StoreShiftStatus.Open)
            throw new BadRequestException("Növbə artıq bağlanıb.");
        if (shift.CashierUserId != _currentUser.UserId && !_currentUser.HasPermission(Domain.Constants.AppPermissions.StoreReportView))
            throw new BadRequestException("Başqa kassirin növbəsini yalnız hesabat icazəsi olan istifadəçi bağlaya bilər.");
        if (dto.ActualCash < 0)
            throw new BadRequestException("Faktiki nağd məbləğ mənfi ola bilməz.");

        var expected = (await BuildReportAsync(shift.Id, ct)).ExpectedCash;
        var actual = Math.Round(dto.ActualCash, 2, MidpointRounding.AwayFromZero);

        shift.Status = StoreShiftStatus.Closed;
        shift.ClosedAtUtc = DateTime.UtcNow;
        shift.ClosedByUserId = _currentUser.UserId;
        shift.ExpectedCash = expected;
        shift.ActualCash = actual;
        shift.CashDifference = actual - expected;
        shift.CloseNote = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        await _repository.SaveChangesAsync(ct);

        return await BuildReportAsync(shift.Id, ct);
    }
}
