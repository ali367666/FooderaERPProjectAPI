using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.RestaurantTables.Dtos;
using Domain.Entities;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.RestaurantTables.Commands.Create;

public class CreateRestaurantTableCommandHandler
    : IRequestHandler<CreateRestaurantTableCommand, RestaurantTableResponse>
{
    private readonly IRestaurantTableRepository _restaurantTableRepository;
    private readonly IRestaurantSectionRepository _sectionRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<CreateRestaurantTableCommandHandler> _logger;

    public CreateRestaurantTableCommandHandler(
        IRestaurantTableRepository restaurantTableRepository,
        IRestaurantSectionRepository sectionRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ILogger<CreateRestaurantTableCommandHandler> logger)
    {
        _restaurantTableRepository = restaurantTableRepository;
        _sectionRepository = sectionRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<RestaurantTableResponse> Handle(
        CreateRestaurantTableCommand request,
        CancellationToken cancellationToken)
    {
        var dto = request.Request;
        var companyId = _currentUserService.CompanyId;
        // the SuperAdmin acts in the branch's company even when no company is picked in the dashboard filter
        if (_currentUserService.IsSuperAdmin)
            companyId = await _restaurantTableRepository.GetRestaurantCompanyIdAsync(dto.RestaurantId, cancellationToken) ?? companyId;
        var trimmedName = dto.Name.Trim();

        _logger.LogInformation(
            "CreateRestaurantTableCommand başladı. RestaurantId: {RestaurantId}, Name: {Name}, CompanyId: {CompanyId}",
            dto.RestaurantId,
            trimmedName,
            companyId);

        // The name is unique within its hall: another hall (a banquet hall, say) may have a table of the same name.
        var sectionId = dto.SectionId is > 0 ? dto.SectionId : null;
        var exists = await _restaurantTableRepository.ExistsByNameAsync(
            companyId,
            dto.RestaurantId,
            sectionId,
            trimmedName,
            cancellationToken);

        var restaurantExists = await _restaurantTableRepository.RestaurantExistsAsync(
            companyId,
            dto.RestaurantId,
            cancellationToken);

        if (!restaurantExists)
        {
            _logger.LogWarning(
                "RestaurantTable yaradılmadı. Restaurant tapılmadı və ya tenant-a aid deyil. RestaurantId: {RestaurantId}, CompanyId: {CompanyId}",
                dto.RestaurantId,
                companyId);

            throw new NotFoundException("Filial tapılmadı.");
        }

        if (exists)
        {
            _logger.LogWarning(
                "RestaurantTable yaradılmadı. Eyni adda masa artıq mövcuddur. RestaurantId: {RestaurantId}, Name: {Name}, CompanyId: {CompanyId}",
                dto.RestaurantId,
                trimmedName,
                companyId);

            throw new BadRequestException("Bu zalda bu adda masa artıq mövcuddur.");
        }

        if (dto.SectionId is > 0)
        {
            var section = await _sectionRepository.GetByIdAsync(dto.SectionId.Value, companyId, cancellationToken);
            if (section is null || section.RestaurantId != dto.RestaurantId)
                throw new NotFoundException("Zal tapılmadı və ya bu filiala aid deyil.");
        }

        var table = new Domain.Entities.RestaurantTable
        {
            CompanyId = companyId,
            RestaurantId = dto.RestaurantId,
            Name = trimmedName,
            Capacity = dto.Capacity ?? 0,
            IsActive = true,
            IsOccupied = false,
            HourlyRate = dto.HourlyRate,
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim(),
            Type = dto.Type,
            SectionId = dto.SectionId is > 0 ? dto.SectionId : null
        };

        await _restaurantTableRepository.AddAsync(table, cancellationToken);
        await _restaurantTableRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "RestaurantTable",
                    EntityId = table.Id.ToString(),
                    ActionType = "Create",
                    Message = $"Masa yaradıldı. Id: {table.Id}, Filial: {table.RestaurantId}, Ad: {table.Name}, Tutum: {table.Capacity}, Aktiv: {AzerbaijaniNames.Value(table.IsActive)}, Dolu: {AzerbaijaniNames.Value(table.IsOccupied)}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "RestaurantTable üçün audit log yazıldı. TableId: {TableId}",
                table.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "RestaurantTable create audit log yazılarkən xəta baş verdi. TableId: {TableId}",
                table.Id);
        }

        _logger.LogInformation(
            "RestaurantTable uğurla yaradıldı. TableId: {TableId}, RestaurantId: {RestaurantId}, CompanyId: {CompanyId}",
            table.Id,
            table.RestaurantId,
            companyId);

        return new RestaurantTableResponse
        {
            Id = table.Id,
            RestaurantId = table.RestaurantId,
            RestaurantName = (await _restaurantTableRepository.GetByIdAsync(table.Id, companyId, cancellationToken))?.Restaurant?.Name ?? string.Empty,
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
            HourlyRate = table.HourlyRate,
            Note = table.Note,
            Type = table.Type,
            SectionId = table.SectionId
        };
    }
}