using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCostLayers;

public class GetStoreCostLayersQueryHandler : IRequestHandler<GetStoreCostLayersQuery, StoreCostLayersResponse>
{
    private readonly IStoreCostingRepository _costing;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreCostLayersQueryHandler(IStoreCostingRepository costing, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _costing = costing;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreCostLayersResponse> Handle(GetStoreCostLayersQuery query, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var method = await _costing.GetMethodAsync(companyId, ct);
        if (query.WarehouseId is { } wid) await _access.EnsureWarehouseAsync(wid, ct);

        var rows = await _costing.GetLayersAsync(companyId, query.WarehouseId, query.ProductId, query.OnlyRemaining, ct);
        if (await _access.WarehouseScopeAsync(query.RestaurantId, ct) is { } allowed)
            rows = rows.Where(r => allowed.Contains(r.WarehouseId)).ToList();

        var layers = rows.Select(r => new StoreCostLayerResponse
        {
            Id = r.Id,
            WarehouseId = r.WarehouseId,
            WarehouseName = r.WarehouseName,
            ProductId = r.ProductId,
            ProductName = r.ProductName,
            ReceivedAtUtc = r.ReceivedAtUtc,
            OriginalQuantity = r.OriginalQuantity,
            RemainingQuantity = r.RemainingQuantity,
            UnitCost = r.UnitCost,
            Value = Math.Round(r.RemainingQuantity * r.UnitCost, 2, MidpointRounding.AwayFromZero),
            DocumentType = r.DocumentType,
            DocumentNo = r.DocumentNo,
            IsOpeningBalance = r.IsOpeningBalance,
        }).ToList();

        return new StoreCostLayersResponse
        {
            Method = (int)method,
            TotalQuantity = layers.Sum(l => l.RemainingQuantity),
            TotalValue = layers.Sum(l => l.Value),
            Layers = layers,
        };
    }
}
