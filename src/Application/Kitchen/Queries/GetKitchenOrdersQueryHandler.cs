using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Kitchen.Dtos;
using MediatR;

namespace Application.Kitchen.Queries;

public class GetKitchenOrdersQueryHandler : IRequestHandler<GetKitchenOrdersQuery, List<KitchenOrderLineResponse>>
{
    private readonly IOrderLineRepository _orderLineRepository;
    private readonly ICompanySettingsRepository _settingsRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetKitchenOrdersQueryHandler(
        IOrderLineRepository orderLineRepository,
        ICompanySettingsRepository settingsRepository,
        ICurrentUserService currentUserService)
    {
        _settingsRepository = settingsRepository;
        _orderLineRepository = orderLineRepository;
        _currentUserService = currentUserService;
    }

    public async Task<List<KitchenOrderLineResponse>> Handle(
        GetKitchenOrdersQuery request,
        CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.IsSuperAdmin && request.CompanyId.GetValueOrDefault() > 0
            ? request.CompanyId!.Value
            : _currentUserService.CompanyId;

        // Without kitchen approval an order only goes to the kitchen as a printed ticket - it never appears on the kitchen screen.
        var settings = await _settingsRepository.GetByCompanyIdAsync(companyId, cancellationToken);
        if (settings is not { KitchenApprovalRequired: true })
            return new List<KitchenOrderLineResponse>();

        var lines = await _orderLineRepository.GetKitchenLinesByCompanyAsync(
            companyId,
            cancellationToken);

        return lines.Select(x => new KitchenOrderLineResponse
            {
                OrderLineId = x.Id,
                OrderId = x.OrderId,
                OrderNumber = x.Order.OrderNumber,
                TableName = x.Order.Table.Name,
                RestaurantName = x.Order.Restaurant.Name,
                MenuItemId = x.MenuItemId,
                MenuItemName = x.DisplayName,
                Quantity = x.Quantity,
                Note = x.Note,
                HoldUntilUtc = x.HoldUntilUtc,
                RestaurantId = x.Order.RestaurantId,
                WaiterName = x.Order.Waiter is null ? string.Empty : $"{x.Order.Waiter.FirstName} {x.Order.Waiter.LastName}".Trim(),
                StartedAtUtc = x.KitchenStartedAtUtc,
                ReadyAtUtc = x.KitchenReadyAtUtc,
                OrderStatus = x.Order.Status,
                KitchenStatus = x.Status,
                CreatedAt = x.CreatedAtUtc
            })
            .OrderBy(x => x.CreatedAt)
            .ToList();
    }
}
