using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantSection.Dtos;
using MediatR;

namespace Application.RestaurantSection.Commands;

public class SetRestaurantSectionPosTileSizeCommandHandler : IRequestHandler<SetRestaurantSectionPosTileSizeCommand, RestaurantSectionResponse>
{
    public const decimal MinSize = 0.5m;
    public const decimal MaxSize = 1.5m;

    private readonly IRestaurantSectionRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public SetRestaurantSectionPosTileSizeCommandHandler(IRestaurantSectionRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<RestaurantSectionResponse> Handle(SetRestaurantSectionPosTileSizeCommand request, CancellationToken cancellationToken)
    {
        if (request.Size is { } size && (size < MinSize || size > MaxSize))
            throw new BadRequestException("Masa ölçüsü 50% ilə 150% arasında olmalıdır.");

        var companyId = _currentUserService.CompanyId;
        var section = companyId > 0
            ? await _repository.GetByIdAsync(request.Id, companyId, cancellationToken)
            : await _repository.GetByIdInAnyCompanyAsync(request.Id, cancellationToken);
        if (section is null || !_currentUserService.CanAccessCompany(section.CompanyId))
            throw new NotFoundException("Bölmə tapılmadı.");

        section.PosTileSize = request.Size is { } s ? Math.Round(s, 2) : null;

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
