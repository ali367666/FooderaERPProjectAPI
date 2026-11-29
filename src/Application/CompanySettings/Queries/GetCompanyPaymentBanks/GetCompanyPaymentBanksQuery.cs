using Application.CompanySettings.Dtos.Response;
using MediatR;

namespace Application.CompanySettings.Queries.GetCompanyPaymentBanks;

/// <summary>The banks a company has switched on (SuperAdmin only).</summary>
public record GetCompanyPaymentBanksQuery(int CompanyId) : IRequest<List<PaymentBankStatusResponse>>;
