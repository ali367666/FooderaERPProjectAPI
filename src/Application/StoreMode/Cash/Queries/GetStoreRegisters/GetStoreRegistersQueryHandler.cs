using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Application.StoreMode.Cash.Queries.GetStoreRegisters;

public class GetStoreRegistersQueryHandler : StoreCashHandlerBase, IRequestHandler<GetStoreRegistersQuery, List<StoreCashRegisterResponse>>
{
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreRegistersQueryHandler(
        IStoreRepository repository, IStoreCustomerRepository customers, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(repository, customers, currentUser)
    {
        _access = access;
    }

    public async Task<List<StoreCashRegisterResponse>> Handle(GetStoreRegistersQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var registers = await _repository.GetRegistersAsync(companyId, query.RestaurantId, ct);
        if (await _access.AllowedBranchesAsync(ct) is { } allowedBranches)
            registers = registers.Where(r => allowedBranches.Contains(r.RestaurantId)).ToList();
        var open = await _repository.GetOpenShiftsAsync(companyId, registers.Select(r => r.Id).ToList(), ct);
        var names = await _repository.GetUserNamesAsync(open.Select(s => s.CashierUserId), ct);
        var fiscalBranches = await _repository.GetFiscalBranchIdsAsync(companyId, ct);

        return registers.Select(r =>
        {
            var shift = open.FirstOrDefault(s => s.StoreCashRegisterId == r.Id);
            return new StoreCashRegisterResponse
            {
                Id = r.Id,
                RestaurantId = r.RestaurantId,
                RestaurantName = r.Restaurant?.Name ?? string.Empty,
                WarehouseId = r.WarehouseId,
                WarehouseName = r.Warehouse?.Name ?? string.Empty,
                Name = r.Name,
                IsActive = r.IsActive,
                HasFiscalDevice = fiscalBranches.Contains(r.RestaurantId),
                OpenShiftId = shift?.Id,
                OpenShiftCashierName = shift is not null && names.TryGetValue(shift.CashierUserId, out var n) ? n : null,
            };
        }).ToList();
    }
}
