using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.Stock.Queries.GetStoreMovements;

public class GetStoreMovementsQueryHandler : StoreStockHandlerBase, IRequestHandler<GetStoreMovementsQuery, List<StoreStockMovementResponse>>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreMovementsQueryHandler(
        IStoreRepository repository, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _repository = repository;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<List<StoreStockMovementResponse>> Handle(GetStoreMovementsQuery query, CancellationToken ct)
    {
        // Days follow the same business-day cut-off as the other reports.
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;

        if (query.WarehouseId is { } wid) await _access.EnsureWarehouseAsync(wid, ct);
        var rows = await _repository.SearchMovementsAsync(
            _currentUser.CompanyId, query.WarehouseId, query.ProductId, fromUtc, toUtc, Math.Clamp(query.Take, 1, 500), ct);
        if (await _access.AllowedWarehousesAsync(ct) is { } allowedWarehouses)
            rows = rows.Where(r => allowedWarehouses.Contains(r.WarehouseId)).ToList();
        var names = await _repository.GetUserNamesAsync(rows.Select(r => r.CreatedByUserId).OfType<int>(), ct);

        return rows.Select(m => new StoreStockMovementResponse
        {
            Id = m.Id,
            CreatedAtUtc = m.CreatedAtUtc,
            CreatedByUserName = m.CreatedByUserId is { } id && names.TryGetValue(id, out var n) ? n : null,
            WarehouseId = m.WarehouseId,
            WarehouseName = m.Warehouse?.Name ?? string.Empty,
            ProductId = m.StoreProductId,
            ProductName = m.StoreProduct?.Name ?? string.Empty,
            Type = m.Type,
            TypeName = m.Type.ToString(),
            Quantity = m.Quantity,
            BalanceBefore = m.BalanceBefore,
            BalanceAfter = m.BalanceAfter,
            UnitCost = m.UnitCost,
            DocumentNo = m.DocumentNo,
            Reason = m.Reason,
        }).ToList();
    }
}
