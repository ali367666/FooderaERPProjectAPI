using Application.StoreMode.Reports.Dtos.Response;
using MediatR;

namespace Application.StoreMode.Reports.Queries.GetStoreBonusReport;

public record GetStoreBonusReportQuery(DateTime From, DateTime To) : IRequest<StoreBonusReportResponse>;
