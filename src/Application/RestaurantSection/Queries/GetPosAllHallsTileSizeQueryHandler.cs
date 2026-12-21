using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Queries;

public class GetPosAllHallsTileSizeQueryHandler : IRequestHandler<GetPosAllHallsTileSizeQuery, PosAllHallsTileSizeDto>
{
    private readonly IRestaurantRepository _restaurants;
    private readonly ICurrentUserService _currentUserService;

    public GetPosAllHallsTileSizeQueryHandler(IRestaurantRepository restaurants, ICurrentUserService currentUserService)
    {
        _restaurants = restaurants;
        _currentUserService = currentUserService;
    }

    public async Task<PosAllHallsTileSizeDto> Handle(GetPosAllHallsTileSizeQuery request, CancellationToken cancellationToken)
    {
        var restaurant = await _restaurants.GetByIdAsync(request.RestaurantId, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            throw new NotFoundException("Filial tapılmadı.");

        return new PosAllHallsTileSizeDto { RestaurantId = restaurant.Id, Size = restaurant.PosAllHallsTileSize };
    }
}
