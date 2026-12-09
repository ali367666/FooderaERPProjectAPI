using Application.MenuCategories;
using Application.Common.Interfaces;
using System.Text.Json;
using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.MenuCategories.Commands.Update;

public class UpdateMenuCategoryCommandHandler
    : IRequestHandler<UpdateMenuCategoryCommand>
{
    private readonly IMenuCategoryRepository _menuCategoryRepository;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<UpdateMenuCategoryCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public UpdateMenuCategoryCommandHandler(
        IMenuCategoryRepository menuCategoryRepository,
        IAuditLogService auditLogService,
        ILogger<UpdateMenuCategoryCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _menuCategoryRepository = menuCategoryRepository;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task Handle(UpdateMenuCategoryCommand request, CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.ResolveCompanyId(request.CompanyId);
        _logger.LogInformation(
            "UpdateMenuCategoryCommand başladı. Id: {Id}, CompanyId: {CompanyId}",
            request.Id,
            companyId);

        var entity = await _menuCategoryRepository.GetByIdAsync(
            request.Id,
            companyId,
            cancellationToken);

        if (entity is null)
        {
            _logger.LogWarning(
                "MenuCategory update olunmadı. Tapılmadı. Id: {Id}, CompanyId: {CompanyId}",
                request.Id,
                companyId);

            throw new NotFoundException("Menu kateqoriyası tapılmadı.");
        }

        var normalizedName = request.Request.Name.Trim();

        var duplicateExists = await _menuCategoryRepository.ExistsByNameAsync(
            companyId,
            normalizedName,
            cancellationToken);

        if (duplicateExists &&
            !string.Equals(entity.Name, normalizedName, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "MenuCategory update olunmadı. Duplicate name. Id: {Id}, Name: {Name}",
                request.Id,
                normalizedName);

            throw new BadRequestException("Bu adda menu kateqoriyası artıq mövcuddur.");
        }

        var oldValues = JsonSerializer.Serialize(new
        {
            entity.Id,
            entity.CompanyId,
            entity.Name,
            entity.Description,
            entity.IsActive
        });

        entity.Name = normalizedName;
        entity.Description = string.IsNullOrWhiteSpace(request.Request.Description)
            ? null
            : request.Request.Description.Trim();
        entity.ImageUrl = string.IsNullOrWhiteSpace(request.Request.ImageUrl)
            ? null
            : request.Request.ImageUrl.Trim();
        await MenuCategoryParentRule.EnsureValidAsync(
            _menuCategoryRepository, companyId, entity.Id, request.Request.ParentCategoryId, cancellationToken);

        entity.IsActive = request.Request.IsActive;
        entity.IsSetCategory = request.Request.IsSetCategory;
        entity.ExcludeFromDiscount = request.Request.ExcludeFromDiscount;
        entity.ParentCategoryId = request.Request.ParentCategoryId;

        _menuCategoryRepository.Update(entity);
        await _menuCategoryRepository.SaveChangesAsync(cancellationToken);

        var newValues = JsonSerializer.Serialize(new
        {
            entity.Id,
            entity.CompanyId,
            entity.Name,
            entity.Description,
            entity.IsActive
        });

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "MenuCategory",
                    EntityId = entity.Id.ToString(),
                    ActionType = "Update",
                    OldValues = oldValues,
                    NewValues = newValues,
                    Message = $"Menyu kateqoriyası yeniləndi. Id: {entity.Id}, Ad: {entity.Name}, Şirkət: {entity.CompanyId}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "MenuCategory üçün audit log yazıldı. MenuCategoryId: {MenuCategoryId}",
                entity.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "MenuCategory update audit log yazılarkən xəta baş verdi. MenuCategoryId: {MenuCategoryId}",
                entity.Id);
        }

        _logger.LogInformation(
            "MenuCategory uğurla yeniləndi. Id: {Id}, CompanyId: {CompanyId}",
            entity.Id,
            entity.CompanyId);
    }
}