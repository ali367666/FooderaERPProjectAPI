using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.FiscalDevice.Dtos;
using MediatR;

namespace Application.FiscalDevice.Commands;

public class CreateFiscalDeviceCommandHandler : IRequestHandler<CreateFiscalDeviceCommand, FiscalDeviceResponse>
{
    private readonly IFiscalDeviceRepository _repository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICurrentUserService _currentUserService;

    public CreateFiscalDeviceCommandHandler(
        IFiscalDeviceRepository repository,
        IRestaurantRepository restaurantRepository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _restaurantRepository = restaurantRepository;
        _currentUserService = currentUserService;
    }

    public async Task<FiscalDeviceResponse> Handle(CreateFiscalDeviceCommand request, CancellationToken cancellationToken)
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
            throw new BadRequestException("Bu adda fiskal cihaz artıq mövcuddur.");

        var device = new Domain.Entities.FiscalDevice
        {
            CompanyId = companyId,
            RestaurantId = dto.RestaurantId,
            Name = name,
            Provider = dto.Provider,
            ConnectionInfo = string.IsNullOrWhiteSpace(dto.ConnectionInfo) ? null : dto.ConnectionInfo.Trim(),
            IsActive = dto.IsActive,
            Settings = FiscalDeviceSettingsRule.Resolve(_currentUserService.IsSuperAdmin, dto.Provider, dto.Settings, null)
        };

        await _repository.AddAsync(device, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return Map(device, _currentUserService.IsSuperAdmin);
    }

    internal static FiscalDeviceResponse Map(Domain.Entities.FiscalDevice d, bool withSettings) => new()
    {
        Id = d.Id,
        RestaurantId = d.RestaurantId,
        Name = d.Name,
        Provider = d.Provider,
        ConnectionInfo = d.ConnectionInfo,
        Settings = withSettings ? d.Settings : null,
        IsActive = d.IsActive
    };
}
