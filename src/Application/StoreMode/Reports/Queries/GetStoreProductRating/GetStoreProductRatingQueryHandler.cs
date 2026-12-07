using Application.StoreMode.Reports.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreProductRating;

public class GetStoreProductRatingQueryHandler : StoreReportsHandlerBase, IRequestHandler<GetStoreProductRatingQuery, StoreProductRatingResponse>
{
    private readonly IStoreReportRepository _reports;
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public GetStoreProductRatingQueryHandler(
        IStoreReportRepository reports, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
    {
        _reports = reports;
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StoreProductRatingResponse> Handle(GetStoreProductRatingQuery q, CancellationToken ct)
    {
        var companyId = _currentUser.CompanyId;
        var (fromUtc, toUtc) = Bounds(q.From, q.To);
        var branches = await _access.BranchScopeAsync(q.RestaurantId, ct);
        var lines = await _reports.GetSaleDetailLinesAsync(companyId, fromUtc, toUtc, branches, null, null, null, ct);

        var grouped = lines.GroupBy(l => l.ProductId).Select(g => new
        {
            ProductId = g.Key,
            Name = g.First().ProductName,
            Quantity = g.Sum(l => l.Quantity),
            Amount = R2(g.Sum(l => l.LineTotal)),
        }).ToList();

        var ordered = (q.Least
                ? grouped.OrderBy(g => g.Quantity).ThenBy(g => g.Amount)
                : grouped.OrderByDescending(g => g.Quantity).ThenByDescending(g => g.Amount))
            .ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
            .Take(Math.Clamp(q.Take, 1, 1000))
            .ToList();

        var info = await _reports.GetProductInfoAsync(companyId, ordered.Select(o => o.ProductId).ToList(), ct);
        return new StoreProductRatingResponse
        {
            From = q.From.Date,
            To = q.To.Date,
            Least = q.Least,
            ProductCount = grouped.Count,
            TotalQuantity = grouped.Sum(g => g.Quantity),
            TotalAmount = R2(grouped.Sum(g => g.Amount)),
            Rows = ordered.Select((o, i) =>
            {
                info.TryGetValue(o.ProductId, out var p);
                return new StoreProductRatingRow
                {
                    Rank = i + 1,
                    ProductId = o.ProductId,
                    Sku = p?.Sku,
                    Barcode = p?.Barcode,
                    ProductName = o.Name,
                    SalePrice = p?.SalePrice ?? 0m,
                    Quantity = o.Quantity,
                    Amount = o.Amount,
                };
            }).ToList(),
        };
    }
}
