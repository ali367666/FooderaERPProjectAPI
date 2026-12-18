using MediatR;

namespace Application.Orders.Commands.PrintCancellations;

/// <summary>Prints the cancellation slips of an order that have not been printed yet; returns how many products were on them.</summary>
public record PrintOrderCancellationsCommand(int OrderId) : IRequest<int>;
