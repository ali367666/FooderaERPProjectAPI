using Application.Orders.Dtos.Request;
using Application.Orders.Dtos.Response;
using MediatR;

namespace Application.Orders.Commands.EditReceiptLine;

public record EditReceiptLineCommand(int OrderId, int LineId, EditReceiptLineRequest Request) : IRequest<ReceiptEditResponse>;
