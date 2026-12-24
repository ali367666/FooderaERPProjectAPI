using MediatR;

namespace Application.Orders.Commands.PrintCancellations;

/// <summary>Prints the cancellation slips of an order that have not been printed yet; returns how many products were on them.</summary>
public record PrintOrderCancellationsCommand(int OrderId) : IRequest<CancellationSlipResult>;

/// <param name="Count">How many products were on the slips.</param>
/// <param name="NotReached">Names of the printers that had to get a slip and did not: the till tells the cashier.</param>
public record CancellationSlipResult(int Count, List<string> NotReached);
