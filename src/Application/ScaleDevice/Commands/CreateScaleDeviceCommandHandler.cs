using Application.ScaleDevice;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.ScaleDevice.Dtos;
using MediatR;

namespace Application.ScaleDevice.Commands;

public class CreateScaleDeviceCommandHandler : IRequestHandler<CreateScaleDeviceCommand, ScaleDeviceResponse>
{
    private readonly IScaleDeviceRepository _repository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICurrentUserService _currentUserService;

    public CreateScaleDeviceCommandHandler(
        IScaleDeviceRepository repository, IRestaurantRepository restaurantRepository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _restaurantRepository = restaurantRepository;
        _currentUserService = currentUserService;
    }

    public async Task<ScaleDeviceResponse> Handle(CreateScaleDeviceCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dto = request.Request;

        ScaleSettingsRule.EnsureValid(
            dto.ExportColumns, dto.ExportDelimiter, dto.ExportExtension, dto.ReadHost, dto.ReadPort, dto.ReadPattern);

        var restaurant = await _restaurantRepository.GetByIdAsync(dto.RestaurantId, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
            throw new NotFoundException("Filial tapılmadı.");

        // the SuperAdmin in the all-companies view has no company of their own: the branch decides it
        companyId = restaurant.CompanyId;

        var name = dto.Name.Trim();
        if (await _repository.ExistsByNameAsync(dto.RestaurantId, name, null, cancellationToken))
            throw new BadRequestException("Bu adda tərəzi artıq mövcuddur.");

        var device = new Domain.Entities.ScaleDevice
        {
            CompanyId = companyId,
            RestaurantId = dto.RestaurantId,
            Name = name,
            Brand = string.IsNullOrWhiteSpace(dto.Brand) ? null : dto.Brand.Trim(),
            ConnectionInfo = string.IsNullOrWhiteSpace(dto.ConnectionInfo) ? null : dto.ConnectionInfo.Trim(),
            IsActive = dto.IsActive,
            ExportColumns = string.IsNullOrWhiteSpace(dto.ExportColumns) ? null : dto.ExportColumns.Trim(),
            ExportDelimiter = string.IsNullOrWhiteSpace(dto.ExportDelimiter) ? null : dto.ExportDelimiter.Trim(),
            ExportHeader = dto.ExportHeader,
            ExportExtension = string.IsNullOrWhiteSpace(dto.ExportExtension) ? null : dto.ExportExtension.Trim(),
            ReadHost = string.IsNullOrWhiteSpace(dto.ReadHost) ? null : dto.ReadHost.Trim(),
            ReadPort = dto.ReadPort,
            ReadCommand = string.IsNullOrWhiteSpace(dto.ReadCommand) ? null : dto.ReadCommand.Trim(),
            ReadPattern = string.IsNullOrWhiteSpace(dto.ReadPattern) ? null : dto.ReadPattern.Trim()
        };

        await _repository.AddAsync(device, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return Map(device);
    }

    internal static ScaleDeviceResponse Map(Domain.Entities.ScaleDevice d) => new()
    {
        Id = d.Id,
        RestaurantId = d.RestaurantId,
        Name = d.Name,
        Brand = d.Brand,
        ConnectionInfo = d.ConnectionInfo,
        IsActive = d.IsActive,
        ExportColumns = d.ExportColumns,
        ExportDelimiter = d.ExportDelimiter,
        ExportHeader = d.ExportHeader,
        ExportExtension = d.ExportExtension,
        ReadHost = d.ReadHost,
        ReadPort = d.ReadPort,
        ReadCommand = d.ReadCommand,
        ReadPattern = d.ReadPattern
    };
}
