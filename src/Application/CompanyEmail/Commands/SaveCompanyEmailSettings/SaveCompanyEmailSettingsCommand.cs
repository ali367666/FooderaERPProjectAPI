using Application.CompanyEmail.Dtos.Request;
using Application.CompanyEmail.Dtos.Response;
using MediatR;

namespace Application.CompanyEmail.Commands.SaveCompanyEmailSettings;

/// <summary>Carries a password: the MediatR logging writes only the request's name, never its contents.</summary>
public record SaveCompanyEmailSettingsCommand(SaveCompanyEmailSettingsRequest Request) : IRequest<CompanyEmailSettingsDto>;
