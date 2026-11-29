using Application.Orders.Dtos.Request;
using Application.Orders.Dtos.Response;
using MediatR;

namespace Application.Orders.Commands.ChangeReceiptPayment;

public record ChangeReceiptPaymentCommand(int OrderId, ChangeReceiptPaymentRequest Request) : IRequest<ReceiptEditResponse>;
