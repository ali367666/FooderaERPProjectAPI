using Application.Orders.Dtos.Response;
using MediatR;

namespace Application.Orders.Commands.RetryFiscal;

/// <summary>Sends a restaurant sale to the fiscal register again after it did not get through.</summary>
public record RetryOrderFiscalCommand(int OrderId) : IRequest<OrderFiscalResponse>;
