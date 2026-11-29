using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreCustomerDebtReport;

public record GetStoreCustomerDebtReportQuery : IRequest<StoreCustomerDebtReportResponse>;
