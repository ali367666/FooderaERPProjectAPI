using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantTables.Dtos;
using MediatR;

namespace Application.RestaurantTables.Queries.GetAll;

public class GetAllRestaurantTablesQueryHandler
    : IRequestHandler<GetAllRestaurantTablesQuery, List<RestaurantTableResponse>>
{
    private readonly IRestaurantTableRepository _restaurantTableRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IOrderRepository _orderRepository;

    public GetAllRestaurantTablesQueryHandler(
        IRestaurantTableRepository restaurantTableRepository,
        ICurrentUserService currentUserService,
        IOrderRepository orderRepository)
    {
        _restaurantTableRepository = restaurantTableRepository;
        _currentUserService = currentUserService;
        _orderRepository = orderRepository;
    }

    public async Task<List<RestaurantTableResponse>> Handle(GetAllRestaurantTablesQuery request, CancellationToken cancellationToken)
    {
        var tables = await _restaurantTableRepository.GetAllAsync(
            _currentUserService.CompanyId,
            cancellationToken);

        var taken = await _orderRepository.GetTableIdsWithOpenOrderAsync(
            tables.Select(x => x.Id).ToList(), _currentUserService.CompanyId, cancellationToken);

        return tables.Select(x => new RestaurantTableResponse
        {
            Id = x.Id,
            RestaurantId = x.RestaurantId,
            RestaurantName = x.Restaurant?.Name ?? string.Empty,
            Name = x.Name,
            Capacity = x.Capacity,
            IsActive = x.IsActive,
            IsOccupied = taken.Contains(x.Id),
            PosX = x.PosX,
            PosY = x.PosY,
            Width = x.Width,
            Height = x.Height,
            Shape = x.Shape,
            Rotation = x.Rotation,
            SectionId = x.SectionId,
            HourlyRate = x.HourlyRate,
            Note = x.Note,
            Type = x.Type
        }).ToList();
    }
}