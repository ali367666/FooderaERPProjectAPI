using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Models;
using Application.Common.Responce;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Positions.Commands.Delete;

public class DeletePositionCommandHandler
    : IRequestHandler<DeletePositionCommand, BaseResponse>
{
    private readonly IPositionRepository _positionRepository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IAuditLogService _auditLogService;
    private readonly ILogger<DeletePositionCommandHandler> _logger;

    public DeletePositionCommandHandler(
        IPositionRepository positionRepository,
        ICurrentUserService currentUserService,
        IAuditLogService auditLogService,
        ILogger<DeletePositionCommandHandler> logger)
    {
        _positionRepository = positionRepository;
        _currentUserService = currentUserService;
        _auditLogService = auditLogService;
        _logger = logger;
    }

    public async Task<BaseResponse> Handle(
        DeletePositionCommand request,
        CancellationToken cancellationToken)
    {
        var companyId = _currentUserService.CompanyId;

        _logger.LogInformation(
            "Deleting Position: requested Id={PositionId}, current user CompanyId={CompanyId}, current user UserId={UserId}",
            request.Id,
            companyId,
            _currentUserService.UserId);

        // As when editing: the SuperAdmin works on any company's position, everyone else only on their own.
        var isSuperAdmin = _currentUserService.IsSuperAdmin;
        if (!isSuperAdmin && companyId <= 0)
        {
            _logger.LogWarning(
                "Delete Position rejected: invalid or missing company context (CompanyId={CompanyId}).",
                companyId);

            return BaseResponse.Fail("Company context is required.");
        }

        var position = isSuperAdmin
            ? await _positionRepository.GetByIdAsync(request.Id, cancellationToken)
            : await _positionRepository.GetByIdAsync(request.Id, companyId, cancellationToken);

        _logger.LogInformation(
            "DEBUG Delete -> RequestId={RequestId}, UserCompanyId={UserCompanyId}, FoundPositionId={FoundPositionId}",
            request.Id,
            companyId,
            position?.Id);

        if (position is null)
        {
            _logger.LogWarning(
                "Delete Position: no row with Id={PositionId} for CompanyId={CompanyId}.",
                request.Id,
                companyId);

            return BaseResponse.Fail("Position not found.");
        }

        var hasEmployees = await _positionRepository.HasAnyEmployeeAsync(
            position.Id,
            cancellationToken);

        if (hasEmployees)
        {
            _logger.LogWarning(
                "Position could not be deleted because it is assigned to employees. PositionId={PositionId}, CompanyId={CompanyId}",
                position.Id,
                companyId);

            return BaseResponse.Fail("This position cannot be deleted because it is assigned to one or more employees.");
        }

        _positionRepository.Delete(position);
        await _positionRepository.SaveChangesAsync(cancellationToken);

        try
        {
            await _auditLogService.LogAsync(
                new AuditLogEntry
                {
                    EntityName = "Position",
                    EntityId = position.Id.ToString(),
                    ActionType = "Delete",
                    Message = $"Position deleted. Id: {position.Id}, Name: {position.Name}, DepartmentId: {position.DepartmentId}",
                    IsSuccess = true
                },
                cancellationToken);

            _logger.LogInformation(
                "Audit log written for Position delete. PositionId={PositionId}",
                position.Id);
        }
        catch (Exception auditEx)
        {
            _logger.LogError(
                auditEx,
                "Error while writing audit log for Position delete. PositionId={PositionId}",
                position.Id);
        }

        _logger.LogInformation(
            "Position deleted successfully. PositionId={PositionId}, CompanyId={CompanyId}",
            position.Id,
            companyId);

        return BaseResponse.Ok("Position deleted successfully.");
    }
}