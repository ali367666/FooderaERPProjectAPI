using Application.StoreMode.Dtos.Response;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Reports;
using Domain.Enums;
using MediatR;

namespace Application.StoreMode.Trade.Queries.SearchStorePurchases;

public class SearchStorePurchasesQueryHandler : StorePurchasesHandlerBase, IRequestHandler<SearchStorePurchasesQuery, StorePurchasePageResponse>
{
    private readonly ICurrentUserService _currentUser;
    private readonly Application.StoreMode.Access.StoreAccessService _access;

    public SearchStorePurchasesQueryHandler(
        IStoreTradeRepository trade, IStoreRepository store, ICurrentUserService currentUser, Application.StoreMode.Access.StoreAccessService access)
        : base(trade, store)
    {
        _currentUser = currentUser;
        _access = access;
    }

    public async Task<StorePurchasePageResponse> Handle(SearchStorePurchasesQuery query, CancellationToken ct)
    {
        DateTime? fromUtc = query.From is { } f ? ReportPeriodResolver.StoreFromUtc(f) : null;
        DateTime? toUtc = query.To is { } t ? ReportPeriodResolver.StoreToUtc(t) : null;
        var pageSize = Math.Clamp(query.PageSize, 1, 200);
        var page = Math.Max(1, query.Page);

        var (items, total) = await _trade.SearchPurchasesAsync(
            _currentUser.CompanyId, query.SupplierId, query.Status, fromUtc, toUtc, query.Term, (page - 1) * pageSize, pageSize, ct,
            await _access.AllowedWarehousesAsync(ct));
        var ids = items.Select(i => i.Id).ToList();
        var paid = await _trade.GetPaidByPurchaseAsync(ids, ct);
        var returned = await _trade.GetReturnedAmountByPurchaseAsync(ids, ct);

        return new StorePurchasePageResponse
        {
            Total = total,
            Items = items.Select(p => new StorePurchaseListItemResponse
            {
                Id = p.Id,
                DocumentNo = p.DocumentNo,
                SupplierName = p.StoreSupplier?.Name ?? string.Empty,
                SupplierInvoiceNo = p.SupplierInvoiceNo,
                PurchaseDate = p.PurchaseDate,
                Status = p.Status,
                Total = p.Total,
                Paid = paid.GetValueOrDefault(p.Id),
                Outstanding = p.Status == StorePurchaseStatus.Confirmed ? StorePaymentService.Outstanding(p, paid, returned) : 0m,
                CreatedAtUtc = p.CreatedAtUtc,
                ConfirmedAtUtc = p.ConfirmedAtUtc,
            }).ToList(),
        };
    }
}
