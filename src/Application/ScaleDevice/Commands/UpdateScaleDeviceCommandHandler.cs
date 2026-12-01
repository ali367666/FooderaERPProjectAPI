using Application.ScaleDevice;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.ScaleDevice.Dtos;
using MediatR;

namespace Application.ScaleDevice.Commands;

public class UpdateScaleDeviceCommandHandler : IRequestHandler<UpdateScaleDeviceCommand, ScaleDeviceResponse>
{
    private readonly IScaleDeviceRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public UpdateScaleDeviceCommandHandler(IScaleDeviceRepository repository, ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<ScaleDeviceResponse> Handle(UpdateScaleDeviceCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dto = request.Request;

        var device = await _repository.GetByIdAsync(dto.Id, companyId, cancellationToken);
        if (device is null)
            throw new NotFoundException("Tərəzi tapılmadı.");

        ScaleSettingsRule.EnsureValid(
            dto.ExportColumns, dto.ExportDelimiter, dto.ExportExtension, dto.ReadHost, dto.ReadPort, dto.ReadPattern);

        var name = dto.Name.Trim();
        if (await _repository.ExistsByNameAsync(device.RestaurantId, name, device.Id, cancellationToken))
            throw new BadRequestException("Bu adda tərəzi artıq mövcuddur.");

        device.Name = name;
        device.Brand = string.IsNullOrWhiteSpace(dto.Brand) ? null : dto.Brand.Trim();
        device.ConnectionInfo = string.IsNullOrWhiteSpace(dto.ConnectionInfo) ? null : dto.ConnectionInfo.Trim();
        device.IsActive = dto.IsActive;
        device.ExportColumns = string.IsNullOrWhiteSpace(dto.ExportColumns) ? null : dto.ExportColumns.Trim();
        device.ExportDelimiter = string.IsNullOrWhiteSpace(dto.ExportDelimiter) ? null : dto.ExportDelimiter.Trim();
        device.ExportHeader = dto.ExportHeader;
        device.ExportExtension = string.IsNullOrWhiteSpace(dto.ExportExtension) ? null : dto.ExportExtension.Trim();
        device.ReadHost = string.IsNullOrWhiteSpace(dto.ReadHost) ? null : dto.ReadHost.Trim();
        device.ReadPort = dto.ReadPort;
        device.ReadCommand = string.IsNullOrWhiteSpace(dto.ReadCommand) ? null : dto.ReadCommand.Trim();
        device.ReadPattern = string.IsNullOrWhiteSpace(dto.ReadPattern) ? null : dto.ReadPattern.Trim();

        _repository.Update(device);
        await _repository.SaveChangesAsync(cancellationToken);

        return CreateScaleDeviceCommandHandler.Map(device);
    }
}
