using Application.Common.Responce;
using MediatR;

namespace Application.CompanySettings.Commands.SetPaymentBanks;

/// <summary>Gives a company exactly these banks (SuperAdmin only); the others are switched off.</summary>
public record SetCompanyPaymentBanksCommand(int CompanyId, List<string> Names) : IRequest<BaseResponse>;
