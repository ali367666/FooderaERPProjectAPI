using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;
using MediatR;

namespace Application.Sync.Commands.CreatePairingCode;

public class CreatePairingCodeCommandHandler : IRequestHandler<CreatePairingCodeCommand, PairingCodeResponse>
{
    private readonly IBranchServerRepository _servers;
    private readonly IRestaurantRepository _restaurants;
    private readonly ICurrentUserService _currentUser;
    private readonly IDeploymentInfo _deployment;

    public CreatePairingCodeCommandHandler(IBranchServerRepository servers, IRestaurantRepository restaurants, ICurrentUserService currentUser, IDeploymentInfo deployment)
    {
        _servers = servers;
        _restaurants = restaurants;
        _currentUser = currentUser;
        _deployment = deployment;
    }

    public async Task<PairingCodeResponse> Handle(CreatePairingCodeCommand request, CancellationToken cancellationToken)
    {
        if (_deployment.IsLocal || !_currentUser.IsSuperAdmin)
            throw new BadRequestException("Bu əməliyyat yalnız platforma administratoru üçündür.");

        var restaurant = await _restaurants.GetByIdAsync(request.Request.RestaurantId, cancellationToken)
            ?? throw new NotFoundException("Filial tapılmadı.");

        var code = SecretHash.NewRegistrationCode();
        var now = DateTime.UtcNow;
        var entity = new BranchPairingCode
        {
            CompanyId = restaurant.CompanyId,
            RestaurantId = restaurant.Id,
            CodeHash = SecretHash.Sha256Hex(SecretHash.NormalizeCode(code)),
            ExpiresAtUtc = now.AddHours(24),
            CreatedByUserId = _currentUser.UserId,
            CreatedAtUtc = now
        };

        await _servers.AddPairingCodeAsync(entity, cancellationToken);
        await _servers.SaveChangesAsync(cancellationToken);

        return new PairingCodeResponse { Code = code, ExpiresAtUtc = entity.ExpiresAtUtc };
    }
}
