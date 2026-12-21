using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantTables.Dtos;
using MediatR;

namespace Application.RestaurantTables.Queries.GetById;

public class GetRestaurantTableByIdQueryHandler
    : IRequestHandler<GetRestaurantTableByIdQuery, RestaurantTableResponse>
{
    private readonly IRestaurantTableRepository _restaurantTableRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IOrderRepository _orderRepository;

    public GetRestaurantTableByIdQueryHandler(
        IRestaurantTableRepository restaurantTableRepository,
        ICurrentUserService currentUserService,
        IOrderRepository orderRepository)
    {
        _restaurantTableRepository = restaurantTableRepository;
        _currentUserService = currentUserService;
        _orderRepository = orderRepository;
    }

    public async Task<RestaurantTableResponse> Handle(GetRestaurantTableByIdQuery request, CancellationToken cancellationToken)
    {
        var table = await _restaurantTableRepository.GetByIdAsync(
            request.Id,
            _currentUserService.CompanyId,
            cancellationToken);

        if (table is null)
            throw new NotFoundException("Masa tapılmadı.");

        var taken = await _orderRepository.GetTableIdsWithOpenOrderAsync(
            new[] { table.Id }, _currentUserService.CompanyId, cancellationToken);

        return new RestaurantTableResponse
        {
            Id = table.Id,
            RestaurantId = table.RestaurantId,
            RestaurantName = table.Restaurant?.Name ?? string.Empty,
            Name = table.Name,
            Capacity = table.Capacity,
            IsActive = table.IsActive,
            IsOccupied = taken.Contains(table.Id),
            PosX = table.PosX,
            PosY = table.PosY,
            Width = table.Width,
            Height = table.Height,
            Shape = table.Shape,
            Rotation = table.Rotation,
            SectionId = table.SectionId,
            HourlyRate = table.HourlyRate,
            Note = table.Note,
            Type = table.Type
        };
    }
}