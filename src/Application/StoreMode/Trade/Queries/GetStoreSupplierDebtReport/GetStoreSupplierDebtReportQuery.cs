using Application.StoreMode.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Trade.Queries.GetStoreSupplierDebtReport;

public record GetStoreSupplierDebtReportQuery : IRequest<StoreSupplierDebtReportResponse>;
