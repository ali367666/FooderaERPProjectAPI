using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Printer.Dtos;
using MediatR;

namespace Application.Printer.Commands;

public class CreatePrinterCommandHandler : IRequestHandler<CreatePrinterCommand, PrinterResponse>
{
    private readonly IPrinterRepository _repository;
    private readonly IPrinterStationTypeRepository _stationTypeRepository;
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICurrentUserService _currentUserService;

    public CreatePrinterCommandHandler(
        IPrinterRepository repository,
        IPrinterStationTypeRepository stationTypeRepository,
        IRestaurantRepository restaurantRepository,
        ICurrentUserService currentUserService)
    {
        _restaurantRepository = restaurantRepository;
        _repository = repository;
        _stationTypeRepository = stationTypeRepository;
        _currentUserService = currentUserService;
    }

    public async Task<PrinterResponse> Handle(CreatePrinterCommand request, CancellationToken cancellationToken)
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
            throw new BadRequestException("Bu adda printer artıq mövcuddur.");

        var stationType = await _stationTypeRepository.GetByIdAsync(dto.StationTypeId, companyId, cancellationToken);
        if (stationType is null)
            throw new NotFoundException("Stansiya tapılmadı.");

        if (dto.IsPrimary)
        {
            var currentPrimary = await _repository.GetPrimaryAsync(companyId, dto.RestaurantId, null, cancellationToken);
            if (currentPrimary is not null)
            {
                currentPrimary.IsPrimary = false;
                _repository.Update(currentPrimary);
            }
        }

        if (dto.IsChiefPrinter)
        {
            var currentChief = await _repository.GetChiefAsync(companyId, dto.RestaurantId, null, cancellationToken);
            if (currentChief is not null)
            {
                currentChief.IsChiefPrinter = false;
                _repository.Update(currentChief);
            }
        }

        var printer = new Domain.Entities.Printer
        {
            CompanyId = companyId,
            RestaurantId = dto.RestaurantId,
            Name = name,
            StationTypeId = stationType.Id,
            IpAddress = string.IsNullOrWhiteSpace(dto.WindowsName) ? dto.IpAddress.Trim() : string.Empty,
            WindowsName = string.IsNullOrWhiteSpace(dto.WindowsName) ? null : dto.WindowsName.Trim(),
            Port = dto.Port,
            IsActive = dto.IsActive,
            IsPrimary = dto.IsPrimary,
            IsChiefPrinter = dto.IsChiefPrinter,
            Language = dto.Language,
            OpensDrawer = dto.OpensDrawer
        };

        await _repository.AddAsync(printer, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        printer.StationType = stationType;
        return Map(printer);
    }

    internal static PrinterResponse Map(Domain.Entities.Printer p) => new()
    {
        Id = p.Id,
        RestaurantId = p.RestaurantId,
        Name = p.Name,
        StationTypeId = p.StationTypeId,
        StationTypeName = p.StationType?.Name ?? "",
        IpAddress = p.IpAddress,
        WindowsName = p.WindowsName,
        Port = p.Port,
        IsActive = p.IsActive,
        IsPrimary = p.IsPrimary,
        IsChiefPrinter = p.IsChiefPrinter,
        Language = p.Language,
        OpensDrawer = p.OpensDrawer
    };
}
