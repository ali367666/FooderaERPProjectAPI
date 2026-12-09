using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Restaurant.Commands.Update;

public sealed class UpdateRestaurantCommandHandler
    : IRequestHandler<UpdateRestaurantCommand, BaseResponse>
{
    private readonly IRestaurantRepository _restaurantRepository;
    private readonly ICompanyRepository _companyRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<UpdateRestaurantCommandHandler> _logger;

    public UpdateRestaurantCommandHandler(
        IRestaurantRepository restaurantRepository,
        ICompanyRepository companyRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ILogger<UpdateRestaurantCommandHandler> logger)
    {
        _restaurantRepository = restaurantRepository;
        _companyRepository = companyRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        UpdateRestaurantCommand request,
        CancellationToken cancellationToken)
    {
        var dto = request.Request;
        dto.CompanyId = _currentUserService.ResolveCompanyId(dto.CompanyId);

        _logger.LogInformation(
            "UpdateRestaurantCommand başladı. RestaurantId: {RestaurantId}, Name: {Name}, CompanyId: {CompanyId}",
            request.Id,
            dto.Name,
            dto.CompanyId);

        var restaurant = await _restaurantRepository.GetByIdAsync(request.Id, cancellationToken);
        if (restaurant is null || !_currentUserService.CanAccessCompany(restaurant.CompanyId))
        {
            _logger.LogWarning(
                "Restaurant update olunmadı. Restaurant tapılmadı. RestaurantId: {RestaurantId}",
                request.Id);

            return BaseResponse.Fail("Filial tapılmadı.");
        }

        var companyExists = await _companyRepository.ExistsAsync(dto.CompanyId, cancellationToken);
        if (!companyExists)
        {
            _logger.LogWarning(
                "Restaurant update olunmadı. Company tapılmadı. CompanyId: {CompanyId}",
                dto.CompanyId);

            return BaseResponse.Fail("Şirkət tapılmadı.");
        }

        if (restaurant.IsHeadOffice)
        {
            if (dto.CompanyId != restaurant.CompanyId)
                return BaseResponse.Fail("Baş ofis başqa şirkətə köçürülə bilməz — əvvəlcə başqa filialı baş ofis edin.");

            if (dto.IsActive == false)
            {
                var branches = await _restaurantRepository.GetByCompanyIdAsync(restaurant.CompanyId, cancellationToken);
                if (branches.Any(b => b.Id != restaurant.Id))
                    return BaseResponse.Fail("Baş ofisi deaktiv etmək olmaz — əvvəlcə başqa filialı baş ofis edin.");
            }
        }

        var duplicateNameExists = await _restaurantRepository.ExistsAsync(
            x => x.Id != request.Id &&
                 x.CompanyId == dto.CompanyId &&
                 x.Name == dto.Name,
            cancellationToken);

        if (duplicateNameExists)
        {
            _logger.LogWarning(
                "Restaurant update olunmadı. Eyni adda restaurant artıq mövcuddur. RestaurantId: {RestaurantId}, Name: {Name}, CompanyId: {CompanyId}",
                request.Id,
                dto.Name,
                dto.CompanyId);

            return BaseResponse.Fail("Bu şirkət daxilində eyni adda filial artıq mövcuddur.");
        }

        var oldName = restaurant.Name;
        var oldDescription = restaurant.Description;
        var oldAddress = restaurant.Address;
        var oldPhone = restaurant.Phone;
        var oldEmail = restaurant.Email;
        var oldCompanyId = restaurant.CompanyId;

        restaurant.Name = dto.Name;
        restaurant.Description = dto.Description;
        restaurant.Address = dto.Address;
        restaurant.Phone = dto.Phone;
        restaurant.Email = dto.Email;
        restaurant.IsActive = dto.IsActive ?? restaurant.IsActive;
        restaurant.CompanyId = dto.CompanyId;

        _restaurantRepository.Update(restaurant);
        await _restaurantRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "Restaurant",
                    EntityId = restaurant.Id.ToString(),
                    ActionType = "Update",
                    Message = $"Filial yeniləndi. Id: {restaurant.Id}, Köhnə ad: {oldName}, Yeni ad: {restaurant.Name}, Köhnə təsvir: {oldDescription}, Yeni təsvir: {restaurant.Description}, Köhnə ünvan: {oldAddress}, Yeni ünvan: {restaurant.Address}, Köhnə telefon: {oldPhone}, Yeni telefon: {restaurant.Phone}, Köhnə e-poçt: {oldEmail}, Yeni e-poçt: {restaurant.Email}, Köhnə şirkət: {oldCompanyId}, Yeni şirkət: {restaurant.CompanyId}",
                    IsSuccess = true,
                    UserId = _currentUserService.UserId
                },
                cancellationToken);

            _logger.LogInformation(
                "Restaurant üçün audit log yazıldı. RestaurantId: {RestaurantId}",
                restaurant.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "Restaurant update audit log yazılarkən xəta baş verdi. RestaurantId: {RestaurantId}",
                restaurant.Id);
        }

        _logger.LogInformation(
            "Restaurant uğurla update olundu. RestaurantId: {RestaurantId}, Name: {Name}, CompanyId: {CompanyId}",
            restaurant.Id,
            restaurant.Name,
            restaurant.CompanyId);

        return BaseResponse.Ok("Restaurant uğurla yeniləndi.");
    }
}