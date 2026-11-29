using Application.Order.Models;
using Application.Orders.Dtos;
using MediatR;

namespace Application.Order.Queries.GetAllOrders;

public record GetAllOrdersQuery(OrderListFilter? Filter = null) : IRequest<List<OrderResponse>>;
