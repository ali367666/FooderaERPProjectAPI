using Application.Orders.Dtos;
using MediatR;

namespace Application.Discounts.Commands.ApplyToOrder;

public class ApplyDiscountToOrderCommand : IRequest<OrderResponse>
{
    public int OrderId { get; set; }
    public string? Code { get; set; }
    /// <summary>Picks the discount itself, which is the only way to apply one without a code.</summary>
    public int? DiscountId { get; set; }
}
