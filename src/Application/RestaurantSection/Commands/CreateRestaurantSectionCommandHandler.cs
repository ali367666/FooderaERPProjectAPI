using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Commands;

public class CreateRestaurantSectionCommandHandler : IRequestHandler<CreateRestaurantSectionCommand, RestaurantSectionResponse>
{
    private readonly IRestaurantSectionRepository _repository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICurrentUserService _currentUserService;

    public CreateRestaurantSectionCommandHandler(
        IRestaurantSectionRepository repository,
        IRestaurantRepository restaurantRepository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _restaurantRepository = restaurantRepository;
        _currentUserService = currentUserService;
    }

    public async Task<RestaurantSectionResponse> Handle(CreateRestaurantSectionCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dto = request.Request;

        var restaurant = await _restaurantRepository.GetByIdAsync(dto.RestaurantId, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            throw new NotFoundException("Filial tapılmadı.");

        // the SuperAdmin in the all-companies view has no company of their own: the branch decides it
        companyId = restaurant.CompanyId;

        var name = dto.Name.Trim();
        if (await _repository.ExistsByNameAsync(dto.RestaurantId, name, null, cancellationToken))
            throw new BadRequestException("Bu adda bölmə artıq mövcuddur.");

        var section = new Domain.Entities.RestaurantSection
        {
            CompanyId = companyId,
            RestaurantId = dto.RestaurantId,
            Name = name,
            IsActive = dto.IsActive,
            IsBanquet = dto.IsBanquet,
            Type = dto.Type
        };

        await _repository.AddAsync(section, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return new RestaurantSectionResponse
        {
            Id = section.Id,
            RestaurantId = section.RestaurantId,
            Name = section.Name,
            IsActive = section.IsActive,
            IsBanquet = section.IsBanquet,
            PosTileSize = section.PosTileSize,
            Type = section.Type
        };
    }
}
