using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using MediatR;

namespace Application.StoreMode.Sales.Queries.SearchStoreSales;

public class SearchStoreSalesQueryHandler : IRequestHandler<SearchStoreSalesQuery, StoreSalePageResponse>
{
    private readonly IStoreRepository _repository;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public SearchStoreSalesQueryHandler(
        Application.StoreMode.Access.StoreAccessService access, IStoreRepository repository, ICurrentUserService currentUser)
    {
        _repository = repository;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreSalePageResponse> Handle(SearchStoreSalesQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;
        var pageSize = Math.Clamp(query.PageSize, 1, 200);
        var page = Math.Max(1, query.Page);

        var (items, total) = await _repository.SearchSalesAsync(
            _currentUser.CompanyId, fromUtc, toUtc, query.ShiftId, query.Status, query.DocumentNo, (page - 1) * pageSize, pageSize,
            await _access.BranchScopeAsync(query.RestaurantId, ct), ct);
        var names = await _repository.GetUserNamesAsync(items.Select(s => s.CreatedByUserId).OfType<int>(), ct);

        return new StoreSalePageResponse
        {
            Total = total,
            Items = items.Select(s => new StoreSaleListItemResponse
            {
                Id = s.Id,
                DocumentNo = s.DocumentNo,
                Status = s.Status,
                CreatedAtUtc = s.CreatedAtUtc,
                CashierName = s.CreatedByUserId is { } id && names.TryGetValue(id, out var n) ? n : null,
                RegisterName = s.StoreCashRegister?.Name,
                Total = s.Total,
                LineCount = s.Lines.Count,
                IsWholesale = s.IsWholesale,
            }).ToList(),
        };
    }
}
