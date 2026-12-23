using MediatR;

namespace Application.Orders.Commands.SetServiceCharge;

/// <summary>
/// "Servis haqqı qeyd etmək" — records the table's service charge, as a sum in manat (0 clears it) or as a
/// percentage that follows the bill when it changes. Either replaces what the order was opened with. It is added
/// to the payment that closes the order. Returns the amount now on the order.
/// </summary>
public record SetOrderServiceChargeCommand(int OrderId, decimal Amount, decimal? Percent = null) : IRequest<decimal>;
