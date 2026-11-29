using Application.CompanyEmail.Dtos.Request;
using MediatR;

namespace Application.CompanyEmail.Commands.SendTestEmail;

public record SendTestEmailCommand(SendTestEmailRequest Request) : IRequest;
