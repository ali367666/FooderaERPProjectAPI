using Application.Common.Interfaces;
using Application.Common.Responce;
using MediatR;

namespace Application.CompanySettings.Commands.SetSalesLock;

/// <summary>Opens or closes changing sales (cancelling them) for a company. Only the platform SuperAdmin may do it.</summary>
public record SetSalesLockCommand(int CompanyId, bool Locked) : IRequest<BaseResponse>;
