using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Commands;

public class SetPosAllHallsTileSizeCommandHandler : IRequestHandler<SetPosAllHallsTileSizeCommand, PosAllHallsTileSizeDto>
{
    private readonly IRestaurantRepository _restaurants;
    private readonly ICurrentUserService _currentUserService;

    public SetPosAllHallsTileSizeCommandHandler(IRestaurantRepository restaurants, ICurrentUserService currentUserService)
    {
        _restaurants = restaurants;
        _currentUserService = currentUserService;
    }

    public async Task<PosAllHallsTileSizeDto> Handle(SetPosAllHallsTileSizeCommand request, CancellationToken cancellationToken)
    {
        if (request.Size is { } size &&
            (size < SetRestaurantSectionPosTileSizeCommandHandler.MinSize || size > SetRestaurantSectionPosTileSizeCommandHandler.MaxSize))
            throw new BadRequestException("Masa ölçüsü 50% ilə 150% arasında olmalıdır.");

        var restaurant = await _restaurants.GetByIdAsync(request.RestaurantId, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            throw new NotFoundException("Filial tapılmadı.");

        restaurant.PosAllHallsTileSize = request.Size is { } s ? Math.Round(s, 2) : null;

        _restaurants.Update(restaurant);
        await _restaurants.SaveChangesAsync(cancellationToken);

        return new PosAllHallsTileSizeDto { RestaurantId = restaurant.Id, Size = restaurant.PosAllHallsTileSize };
    }
}
