using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using Domain.Entities.Sync;
using MediatR;

namespace Application.Sync.Commands.PairServer;

public class PairServerCommandHandler : IRequestHandler<PairServerCommand, PairServerResponse>
{
    private readonly IBranchServerRepository _servers;
    private readonly IDeploymentInfo _deployment;

    private readonly IStaffSecretHasher _staff;

    public PairServerCommandHandler(IBranchServerRepository servers, IDeploymentInfo deployment, IStaffSecretHasher staff)
    {
        _staff = staff;
        _servers = servers;
        _deployment = deployment;
    }

    public async Task<PairServerResponse> Handle(PairServerCommand request, CancellationToken cancellationToken)
    {
        if (_deployment.IsLocal)
            throw new BadRequestException("Restoran serverləri yalnız bulud serverinə qoşulur.");

        var dto = request.Request;
        var name = dto.ServerName.Trim();
        var now = DateTime.UtcNow;

        // Marks the code as used in the same step, so that two servers cannot pair with one code.
        var code = await _servers.TakePairingCodeAsync(
            SecretHash.Sha256Hex(SecretHash.NormalizeCode(dto.Code)), now, cancellationToken)
            ?? throw new BadRequestException("Kod yanlışdır, istifadə olunub və ya vaxtı bitib.");

        var token = SecretHash.NewDeviceKey();
        var server = new BranchServer
        {
            CompanyId = code.CompanyId,
            RestaurantId = code.RestaurantId,
            Name = name.Length > 100 ? name[..100] : name,
            TokenHash = SecretHash.Sha256Hex(token),
            IsActive = true,
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        };

        // One server per branch: the one paired before stops being accepted.
        await _servers.DeactivateBranchServersAsync(code.RestaurantId, cancellationToken);
        await _servers.AddServerAsync(server, cancellationToken);
        await _servers.SaveChangesAsync(cancellationToken);

        code.BranchServerId = server.Id;
        await _servers.SaveChangesAsync(cancellationToken);

        // Two blocks of every table: the one in use and a spare for a long time without internet.
        var blocks = await _servers.AllocateIdBlocksAsync(server.Id, tables: null, perTable: 2, cancellationToken);

        return new PairServerResponse
        {
            BranchServerId = server.Id,
            Token = token,
            CompanyId = server.CompanyId,
            RestaurantId = server.RestaurantId,
            RestaurantName = code.Restaurant.Name,
            StaffKey = await _staff.ExportCompanyKeyAsync(server.CompanyId, cancellationToken),
            IdBlocks = blocks
        };
    }
}
