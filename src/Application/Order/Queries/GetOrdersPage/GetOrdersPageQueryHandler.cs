using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Responce;
using Application.Orders.Dtos;
using Application.Orders.Mapping;
using MediatR;

namespace Application.Order.Queries.GetOrdersPage;

public class GetOrdersPageQueryHandler : IRequestHandler<GetOrdersPageQuery, PagedResponse<OrderResponse>>
{
    private readonly IOrderRepository _orderRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetOrdersPageQueryHandler(IOrderRepository orderRepository, ICurrentUserService currentUserService)
    {
        _orderRepository = orderRepository;
        _currentUserService = currentUserService;
    }

    public async Task<PagedResponse<OrderResponse>> Handle(GetOrdersPageQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize, skip) = PageRequest.Normalize(request.Page, request.PageSize);

        var (orders, total) = await _orderRepository.GetPageAsync(
            _currentUserService.CompanyId,
            request.Filter,
            request.OpenedFromUtc,
            request.OpenedToUtc,
            skip,
            pageSize,
            cancellationToken);

        // The page is read untracked; if older totals had to be corrected, the stored ones are corrected the same way.
        if (OrderTotalsRepair.Apply(orders))
            await _orderRepository.RepairTotalsAsync(orders.Select(o => o.Id).ToList(), cancellationToken);

        return new PagedResponse<OrderResponse>
        {
            Items = orders.Select(OrderResponseMapper.ToResponse).ToList(),
            TotalCount = total,
            Page = page,
            PageSize = pageSize,
        };
    }
}
