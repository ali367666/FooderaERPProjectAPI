using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.RestaurantTables.Dtos;
using MediatR;

namespace Application.RestaurantTable.Commands.UpdateSection;

public class UpdateTableSectionCommandHandler : IRequestHandler<UpdateTableSectionCommand, RestaurantTableResponse>
{
    private readonly IRestaurantTableRepository _tableRepository;
    private readonly IRestaurantSectionRepository _sectionRepository;
    private readonly ICurrentUserService _currentUserService;

    public UpdateTableSectionCommandHandler(
        IRestaurantTableRepository tableRepository,
        IRestaurantSectionRepository sectionRepository,
        ICurrentUserService currentUserService)
    {
        _tableRepository = tableRepository;
        _sectionRepository = sectionRepository;
        _currentUserService = currentUserService;
    }

    public async Task<RestaurantTableResponse> Handle(UpdateTableSectionCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var table = await _tableRepository.GetByIdAsync(request.TableId, companyId, cancellationToken);
        if (table is null)
            throw new NotFoundException("Masa tapılmadı.");

        var sectionId = request.SectionId is > 0 ? request.SectionId : null;
        if (sectionId is not null)
        {
            var section = await _sectionRepository.GetByIdAsync(sectionId.Value, companyId, cancellationToken);
            if (section is null || section.RestaurantId != table.RestaurantId)
                throw new NotFoundException("Zal tapılmadı və ya bu filiala aid deyil.");
        }

        table.SectionId = sectionId;
        _tableRepository.Update(table);
        await _tableRepository.SaveChangesAsync(cancellationToken);

        return new RestaurantTableResponse
        {
            Id = table.Id,
            RestaurantId = table.RestaurantId,
            RestaurantName = table.Restaurant?.Name ?? string.Empty,
            Name = table.Name,
            Capacity = table.Capacity,
            IsActive = table.IsActive,
            IsOccupied = table.IsOccupied,
            PosX = table.PosX,
            PosY = table.PosY,
            Width = table.Width,
            Height = table.Height,
            Shape = table.Shape,
            Rotation = table.Rotation,
            SectionId = table.SectionId,
            HourlyRate = table.HourlyRate,
            Note = table.Note,
            Type = table.Type
        };
    }
}
