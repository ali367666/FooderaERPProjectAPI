using Application.CompanyDataReset.Dtos.Response;
using MediatR;

namespace Application.CompanyDataReset.Queries.GetCompanyDataSummary;

public record GetCompanyDataSummaryQuery(int CompanyId) : IRequest<CompanyDataSummaryResponse>;
