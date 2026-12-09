using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Warehouse.Commands.Delete;

public class DeleteWarehouseCommandHandler : IRequestHandler<DeleteWarehouseCommand, BaseResponse>
{
    private readonly IWarehouseRepository _warehouseRepository;
    private readonly IUserRepository _userRepository;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<DeleteWarehouseCommandHandler> _logger;
    private readonly ICurrentUserService _currentUserService;

    public DeleteWarehouseCommandHandler(
        IWarehouseRepository warehouseRepository,
        IUserRepository userRepository,
        IAuditLogService auditLogService,
        ILogger<DeleteWarehouseCommandHandler> logger,
        ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
        _warehouseRepository = warehouseRepository;
        _userRepository = userRepository;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        DeleteWarehouseCommand request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "DeleteWarehouseCommand started. WarehouseId: {WarehouseId}",
            request.Id);

        var warehouse = await _warehouseRepository.GetByIdAsync(
            request.Id,
            cancellationToken);

        if (warehouse is null || !_currentUserService.CanAccessCompany(warehouse.CompanyId))
        {
            _logger.LogWarning(
                "Warehouse not found. WarehouseId: {WarehouseId}",
                request.Id);

            return new BaseResponse
            {
                Success = false,
                Message = "Anbar tapılmadı."
            };
        }

        // 🔥 OLD VALUES (audit üçün)
        var oldName = warehouse.Name;
        var oldType = warehouse.Type;
        var oldCompanyId = warehouse.CompanyId;
        var oldRestaurantId = warehouse.RestaurantId;
        var oldDriverUserId = warehouse.DriverUserId;

        var linkedUsers = await _userRepository.GetAllByWarehouseIdAsync(warehouse.Id, cancellationToken);
        foreach (var user in linkedUsers)
        {
            user.WarehouseId = null;
            _userRepository.Update(user);
        }
        if (linkedUsers.Count > 0)
            await _userRepository.SaveChangesAsync(cancellationToken);

        _warehouseRepository.Delete(warehouse);
        await _warehouseRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "Warehouse",
                    EntityId = warehouse.Id.ToString(),
                    ActionType = "Delete",
                    Message = $"Anbar silindi. Id: {warehouse.Id}, Ad: {oldName}, Növ: {AzerbaijaniNames.Value(oldType)}, Şirkət: {oldCompanyId}, Filial: {oldRestaurantId}, Sürücü: {oldDriverUserId}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "Warehouse üçün audit log yazıldı. WarehouseId: {WarehouseId}",
                warehouse.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "Warehouse delete audit log yazılarkən xəta baş verdi. WarehouseId: {WarehouseId}",
                warehouse.Id);
        }

        _logger.LogInformation(
            "Warehouse deleted successfully. WarehouseId: {WarehouseId}",
            request.Id);

        return new BaseResponse
        {
            Success = true,
            Message = "Anbar silindi."
        };
    }
}