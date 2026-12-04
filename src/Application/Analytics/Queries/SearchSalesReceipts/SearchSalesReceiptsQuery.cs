using Application.Analytics.Dtos;
using MediatR;

namespace Application.Analytics.Queries.SearchSalesReceipts;

public record SearchSalesReceiptsQuery(SalesReceiptFilter Filter) : IRequest<SalesReceiptsResponse>;
