using Application.CompanyEmail.Dtos.Response;
using MediatR;

namespace Application.CompanyEmail.Queries.GetCompanyEmailSettings;

public record GetCompanyEmailSettingsQuery : IRequest<CompanyEmailSettingsDto>;
