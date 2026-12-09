using Application.Common.Responce;
using Application.Order.Models;
using Application.Orders.Dtos;
using MediatR;

namespace Application.Order.Queries.GetOrdersPage;

/// <param name="Filter">The same filter as the plain list (statuses, branch, paid period...).</param>
/// <param name="OpenedFromUtc">Only the orders opened from this moment on.</param>
/// <param name="OpenedToUtc">Only the orders opened up to this moment.</param>
public record GetOrdersPageQuery(OrderListFilter? Filter, DateTime? OpenedFromUtc, DateTime? OpenedToUtc, int Page, int PageSize)
    : IRequest<PagedResponse<OrderResponse>>;
