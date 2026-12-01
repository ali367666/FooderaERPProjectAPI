using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Domain.Enums;
using MediatR;

namespace Application.CompanySettings.Commands.SetStoreCostMethod;

/// <summary>
/// Sets how a company's store warehouse goods are costed: weighted average (off), FIFO or LIFO. Only the platform SuperAdmin may do it.
/// Switching FIFO / LIFO on makes opening cost layers from the stock that is there now; from then on every delivery is a layer.
/// </summary>
public record SetStoreCostMethodCommand(int CompanyId, StoreCostMethod Method) : IRequest<BaseResponse>;
