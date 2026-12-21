using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Queries;

public class GetAllRestaurantSectionsQueryHandler : IRequestHandler<GetAllRestaurantSectionsQuery, List<RestaurantSectionResponse>>
{
    private readonly IRestaurantSectionRepository _repository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetAllRestaurantSectionsQueryHandler(
        IRestaurantSectionRepository repository,
        IRestaurantRepository restaurantRepository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _restaurantRepository = restaurantRepository;
        _currentUserService = currentUserService;
    }

    public async Task<List<RestaurantSectionResponse>> Handle(GetAllRestaurantSectionsQuery request, CancellationToken cancellationToken)
    {
        // The branch decides the company: the SuperAdmin in the all-companies view has none of their own (company 0).
        var restaurant = await _restaurantRepository.GetByIdAsync(request.RestaurantId, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            return new List<RestaurantSectionResponse>();

        var sections = await _repository.GetAllByRestaurantAsync(restaurant.CompanyId, request.RestaurantId, cancellationToken);
        return sections.Select(x => new RestaurantSectionResponse
        {
            Id = x.Id,
            RestaurantId = x.RestaurantId,
            Name = x.Name,
            IsActive = x.IsActive,
            IsBanquet = x.IsBanquet,
            PosTileSize = x.PosTileSize,
            Type = x.Type
        }).ToList();
    }
}
