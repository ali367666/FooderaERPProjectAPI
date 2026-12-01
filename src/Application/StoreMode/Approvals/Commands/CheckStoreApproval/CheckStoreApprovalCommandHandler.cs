using Application.StoreMode.Approvals.Dtos.Response;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Constants;
using MediatR;

namespace Application.StoreMode.Approvals.Commands.CheckStoreApproval;

public class CheckStoreApprovalCommandHandler : IRequestHandler<CheckStoreApprovalCommand, CheckStoreApprovalResponse>
{
    private readonly StoreApprovalService _approvals;
    private readonly IStoreRepository _repository;

    public CheckStoreApprovalCommandHandler(StoreApprovalService approvals, IStoreRepository repository)
    {
        _approvals = approvals;
        _repository = repository;
    }

    public async Task<CheckStoreApprovalResponse> Handle(CheckStoreApprovalCommand command, CancellationToken ct)
    {
        var dto = command.Request;
        var (permission, what, action) = dto.Action switch
        {
            "ClearCart" => (AppPermissions.StoreSaleRemoveLine, "səbəti təmizləmək", "CartCleared"),
            _ => (AppPermissions.StoreSaleRemoveLine, "səbətdən məhsul silmək", "CartLineRemoved"),
        };

        var approver = await _approvals.RequireAsync(permission, dto.Approval, what, ct);
        if (approver is { } managerId)
        {
            await _approvals.LogAsync(action, "Cart", null, dto.Detail, managerId, dto.Approval?.Reason, ct);
            await _repository.SaveChangesAsync(ct);
        }

        return new CheckStoreApprovalResponse { Approved = true, ByManager = approver is not null };
    }
}
