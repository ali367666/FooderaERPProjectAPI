using Application.StoreMode.Dtos.Response;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.StoreMode.Approvals;
using Domain.Entities.StoreMode;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Cash.Commands.AddStoreCashMovement;

public class AddStoreCashMovementCommandHandler : StoreCashHandlerBase, IRequestHandler<AddStoreCashMovementCommand, StoreShiftReportResponse>
{
    private readonly StoreApprovalService _approvals;

    public AddStoreCashMovementCommandHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser, StoreApprovalService approvals)
        : base(repository, customers, currentUser)
    {
        _approvals = approvals;
    }

    public async Task<StoreShiftReportResponse> Handle(AddStoreCashMovementCommand command, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var dto = command.Request;

        var shift = await _repository.GetShiftAsync(command.ShiftId, companyId, ct)
            ?? throw new NotFoundException("Növbə tapılmadı.");
        if (shift.Status != StoreShiftStatus.Open)
            throw new BadRequestException("Bağlanmış növbəyə mədaxil/məxaric yazmaq olmaz.");
        if (shift.CashierUserId != _currentUser.UserId)
            throw new BadRequestException("Bu növbə başqa kassirindir.");
        if (!Enum.IsDefined(dto.Type))
            throw new BadRequestException("Əməliyyat növü yanlışdır.");
        if (dto.Amount <= 0)
            throw new BadRequestException("Məbləğ 0-dan böyük olmalıdır.");
        if (string.IsNullOrWhiteSpace(dto.Reason))
            throw new BadRequestException("Səbəb yazılmalıdır.");

        var report = await BuildReportAsync(shift.Id, ct);
        var amount = Math.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);
        if (dto.Type == StoreCashMovementType.Out && amount > report.ExpectedCash)
            throw new BadRequestException($"Kassada bu qədər nağd yoxdur (var: {report.ExpectedCash:0.00}).");

        // Cash in and cash out are separate permissions; without the one for this kind a manager's credentials are needed.
        // (The older umbrella permission "StoreCash.Movement" still covers both.)
        var specific = dto.Type == StoreCashMovementType.In
            ? Domain.Constants.AppPermissions.StoreCashMovementIn
            : Domain.Constants.AppPermissions.StoreCashMovementOut;
        int? approver = null;
        if (!_currentUser.HasPermission(Domain.Constants.AppPermissions.StoreCashMovement))
            approver = await _approvals.RequireAsync(specific, dto.Approval, dto.Type == StoreCashMovementType.In ? "kassaya pul daxil etmək" : "kassadan pul çıxarmaq", ct);

        var movement = new StoreCashMovement
        {
            CompanyId = companyId,
            StoreCashShiftId = shift.Id,
            Type = dto.Type,
            Amount = amount,
            Reason = dto.Reason.Trim(),
            ApprovedByUserId = approver,
            CreatedByUserId = _currentUser.UserId,
        };
        await _repository.AddCashMovementAsync(movement, ct);
        await _repository.SaveChangesAsync(ct);

        if (approver is { } managerId)
        {
            await _approvals.LogAsync(dto.Type == StoreCashMovementType.In ? "CashIn" : "CashOut", "CashMovement", movement.Id, null, managerId, dto.Reason, ct);
            await _repository.SaveChangesAsync(ct);
        }

        return await BuildReportAsync(shift.Id, ct);
    }
}
