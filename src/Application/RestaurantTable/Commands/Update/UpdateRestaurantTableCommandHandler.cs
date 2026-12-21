using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.RestaurantTables.Dtos;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.RestaurantTables.Commands.Update;

public class UpdateRestaurantTableCommandHandler
    : IRequestHandler<UpdateRestaurantTableCommand, RestaurantTableResponse>
{
    private readonly IRestaurantTableRepository _restaurantTableRepository;
    private readonly IRestaurantSectionRepository _sectionRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<UpdateRestaurantTableCommandHandler> _logger;

    public UpdateRestaurantTableCommandHandler(
        IRestaurantTableRepository restaurantTableRepository,
        IRestaurantSectionRepository sectionRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ILogger<UpdateRestaurantTableCommandHandler> logger)
    {
        _restaurantTableRepository = restaurantTableRepository;
        _sectionRepository = sectionRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<RestaurantTableResponse> Handle(
        UpdateRestaurantTableCommand request,
        CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;
        var dto = request.Request;
        // the SuperAdmin acts in the branch's company even when no company is picked in the dashboard filter
        if (_currentUserService.IsSuperAdmin)
            companyId = await _restaurantTableRepository.GetRestaurantCompanyIdAsync(dto.RestaurantId, cancellationToken) ?? companyId;
        var trimmedName = dto.Name.Trim();

        _logger.LogInformation(
            "UpdateRestaurantTableCommand başladı. TableId: {TableId}, Name: {Name}, RestaurantId: {RestaurantId}, CompanyId: {CompanyId}",
            request.Id,
            trimmedName,
            dto.RestaurantId,
            companyId);

        var table = await _restaurantTableRepository.GetByIdAsync(
            request.Id,
            companyId,
            cancellationToken);

        if (table is null)
        {
            _logger.LogWarning(
                "RestaurantTable update olunmadı. Masa tapılmadı. TableId: {TableId}, CompanyId: {CompanyId}",
                request.Id,
                companyId);

            throw new NotFoundException("Masa tapılmadı.");
        }

        // The name is unique within its hall (the hall the table will be in after this update).
        var sectionId = dto.SectionId is null ? table.SectionId : (dto.SectionId > 0 ? dto.SectionId : null);
        var exists = await _restaurantTableRepository.ExistsByNameAsync(
            companyId,
            dto.RestaurantId,
            sectionId,
            table.Id,
            trimmedName,
            cancellationToken);

        var restaurantExists = await _restaurantTableRepository.RestaurantExistsAsync(
            companyId,
            dto.RestaurantId,
            cancellationToken);

        if (!restaurantExists)
        {
            _logger.LogWarning(
                "RestaurantTable update olunmadı. Restaurant tapılmadı və ya tenant-a aid deyil. RestaurantId: {RestaurantId}, CompanyId: {CompanyId}",
                dto.RestaurantId,
                companyId);

            throw new NotFoundException("Filial tapılmadı.");
        }

        if (exists)
        {
            _logger.LogWarning(
                "RestaurantTable update olunmadı. Eyni adda masa artıq mövcuddur. TableId: {TableId}, Name: {Name}, RestaurantId: {RestaurantId}, CompanyId: {CompanyId}",
                request.Id,
                trimmedName,
                dto.RestaurantId,
                companyId);

            throw new BadRequestException("Bu zalda bu adda başqa masa artıq mövcuddur.");
        }

        if (dto.SectionId is > 0)
        {
            var section = await _sectionRepository.GetByIdAsync(dto.SectionId.Value, companyId, cancellationToken);
            if (section is null || section.RestaurantId != dto.RestaurantId)
                throw new NotFoundException("Zal tapılmadı və ya bu filiala aid deyil.");
        }

        // 🔥 OLD VALUES (audit üçün)
        var oldRestaurantId = table.RestaurantId;
        var oldName = table.Name;
        var oldCapacity = table.Capacity;
        var oldIsActive = table.IsActive;

        // UPDATE
        table.RestaurantId = dto.RestaurantId;
        table.Name = trimmedName;
        table.Capacity = dto.Capacity ?? 0;
        table.IsActive = dto.IsActive;
        table.HourlyRate = dto.HourlyRate;
        table.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        table.Type = dto.Type;
        if (dto.SectionId is not null)
            table.SectionId = dto.SectionId > 0 ? dto.SectionId : null;

        _restaurantTableRepository.Update(table);
        await _restaurantTableRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "RestaurantTable",
                    EntityId = table.Id.ToString(),
                    ActionType = "Update",
                    Message = $"Masa yeniləndi. Id: {table.Id}, " +
                              $"Köhnə ad: {oldName}, Yeni ad: {table.Name}, " +
                              $"Köhnə filial: {oldRestaurantId}, Yeni filial: {table.RestaurantId}, " +
                              $"Köhnə tutum: {oldCapacity}, Yeni tutum: {table.Capacity}, " +
                              $"Köhnə aktiv: {AzerbaijaniNames.Value(oldIsActive)}, Yeni aktiv: {AzerbaijaniNames.Value(table.IsActive)}",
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
                "RestaurantTable update audit log yazılarkən xəta baş verdi. TableId: {TableId}",
                table.Id);
        }

        _logger.LogInformation(
            "RestaurantTable uğurla yeniləndi. TableId: {TableId}, RestaurantId: {RestaurantId}, CompanyId: {CompanyId}",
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