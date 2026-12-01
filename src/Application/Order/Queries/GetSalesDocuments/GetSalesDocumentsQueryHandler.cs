using Application.Order.Dtos.Response;
using Application.Analytics;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Order.Queries.GetSalesDocuments;

public class GetSalesDocumentsQueryHandler : SalesDocumentsHandlerBase, IRequestHandler<GetSalesDocumentsQuery, SalesDocumentsResponse>
{
    private readonly ISalesDocumentRepository _documents;
    private const int MaxPageSize = 200;

    public GetSalesDocumentsQueryHandler(
        ISalesDocumentRepository documents, ICompanySettingsRepository settings, ICurrentUserService currentUser)
        : base(settings, currentUser)
    {
        _documents = documents;
    }

    public async Task<SalesDocumentsResponse> Handle(GetSalesDocumentsQuery query, CancellationToken ct)
    {
        var request = query.Request;
        var filter = await BuildFilterAsync(request, ct);
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        var summary = await _documents.GetSummaryAsync(filter, ct);
        if (filter.FromUtc is { } from)
        {
            var now = DateTime.UtcNow;
            var previous = SalesReportMath.PreviousWindow(from, filter.ToUtcExclusive ?? now, now);
            var before = await _documents.GetSummaryAsync(filter with { FromUtc = previous.From, ToUtcExclusive = previous.To }, ct);
            summary.SalesChangePercent = SalesReportMath.Change(summary.TotalSales, before.TotalSales);
        }

        var (items, total) = await _documents.GetPageAsync(filter, (page - 1) * pageSize, pageSize, ct);
        return new SalesDocumentsResponse { Summary = summary, Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }
}
