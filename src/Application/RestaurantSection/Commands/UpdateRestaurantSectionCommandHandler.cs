using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Commands;

public class UpdateRestaurantSectionCommandHandler : IRequestHandler<UpdateRestaurantSectionCommand, RestaurantSectionResponse>
{
    private readonly IRestaurantSectionRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public UpdateRestaurantSectionCommandHandler(IRestaurantSectionRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<RestaurantSectionResponse> Handle(UpdateRestaurantSectionCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dto = request.Request;

        var section = companyId > 0
            ? await _repository.GetByIdAsync(dto.Id, companyId, cancellationToken)
            : await _repository.GetByIdInAnyCompanyAsync(dto.Id, cancellationToken);
        if (section is null || !_currentUserService.CanAccessCompany(section.CompanyId))
            throw new NotFoundException("Bölmə tapılmadı.");

        var name = dto.Name.Trim();
        if (await _repository.ExistsByNameAsync(section.RestaurantId, name, section.Id, cancellationToken))
            throw new BadRequestException("Bu adda bölmə artıq mövcuddur.");

        section.Name = name;
        section.IsActive = dto.IsActive;
        section.IsBanquet = dto.IsBanquet;
        section.Type = dto.Type;

        _repository.Update(section);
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
