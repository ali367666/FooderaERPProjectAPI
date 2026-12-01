using Application.Common.Interfaces;
using Application.Common.Responce;
using MediatR;

namespace Application.CompanySettings.Commands.SetKitchenApproval;

/// <summary>Turns the kitchen acceptance step on or off for a company. Only the platform SuperAdmin may do it.</summary>
public record SetKitchenApprovalCommand(int CompanyId, bool Required) : IRequest<BaseResponse>;
