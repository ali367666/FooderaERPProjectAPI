using Application.Order.Dtos.Request;
using MediatR;

namespace Application.Orders.Commands.EmailReceipt;

public record SendReceiptEmailCommand(int OrderId, SendReceiptEmailRequest Request) : IRequest<Unit>;
