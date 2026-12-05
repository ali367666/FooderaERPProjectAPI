using Application.Orders.Dtos;
using MediatR;

namespace Application.Orders.Commands.TableRental;

public record PauseTableRentalCommand(int OrderId) : IRequest<OrderResponse>;
