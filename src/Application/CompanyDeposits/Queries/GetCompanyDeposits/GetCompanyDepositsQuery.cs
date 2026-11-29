using Application.CompanyDeposits.Dtos.Response;
using MediatR;

namespace Application.CompanyDeposits.Queries.GetCompanyDeposits;

public record GetCompanyDepositsQuery : IRequest<CompanyDepositSummaryResponse>;
