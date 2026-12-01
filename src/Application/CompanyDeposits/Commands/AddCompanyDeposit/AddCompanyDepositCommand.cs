using Application.CompanyDeposits.Dtos.Request;
using Application.Common.Responce;
using MediatR;

namespace Application.CompanyDeposits.Commands.AddCompanyDeposit;

public record AddCompanyDepositCommand(AddCompanyDepositRequest Request) : IRequest<BaseResponse>;
