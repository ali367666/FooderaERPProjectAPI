using Application.Common.Responce;
using MediatR;

namespace Application.CompanySettings.Commands.SetStoreCorrections;

/// <summary>Allows or forbids correcting posted store receipts and purchases for a company. Only the platform SuperAdmin may do it.</summary>
public record SetStoreCorrectionsCommand(int CompanyId, bool Allowed) : IRequest<BaseResponse>;
