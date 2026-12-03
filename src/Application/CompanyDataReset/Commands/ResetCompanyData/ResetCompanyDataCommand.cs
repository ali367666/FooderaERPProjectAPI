using Application.CompanyDataReset.Dtos.Request;
using Application.CompanyDataReset.Dtos.Response;
using MediatR;

namespace Application.CompanyDataReset.Commands.ResetCompanyData;

/// <summary>Returns what was deleted.</summary>
public record ResetCompanyDataCommand(ResetCompanyDataRequest Request) : IRequest<List<CompanyDataCountResponse>>;
