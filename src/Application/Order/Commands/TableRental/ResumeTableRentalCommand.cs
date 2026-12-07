using Application.Orders.Dtos;
using MediatR;

namespace Application.Orders.Commands.TableRental;

public record ResumeTableRentalCommand(int OrderId) : IRequest<OrderResponse>;
