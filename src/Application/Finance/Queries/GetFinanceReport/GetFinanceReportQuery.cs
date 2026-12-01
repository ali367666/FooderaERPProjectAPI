using Application.Finance.Dtos;
using MediatR;

namespace Application.Finance.Queries.GetFinanceReport;

public record GetFinanceReportQuery(FinanceReportRequest Request) : IRequest<FinanceReportResponse>;
