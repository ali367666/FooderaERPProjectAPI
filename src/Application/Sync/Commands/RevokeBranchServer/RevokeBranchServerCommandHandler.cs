using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.Sync.Commands.RevokeBranchServer;

public class RevokeBranchServerCommandHandler : IRequestHandler<RevokeBranchServerCommand>
{
    private readonly IBranchServerRepository _servers;
    private readonly ICurrentUserService _currentUser;

    public RevokeBranchServerCommandHandler(IBranchServerRepository servers, ICurrentUserService currentUser)
    {
        _servers = servers;
        _currentUser = currentUser;
    }

    public async Task Handle(RevokeBranchServerCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsSuperAdmin)
            throw new BadRequestException("Bu əməliyyat yalnız platforma administratoru üçündür.");

        var server = await _servers.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("Server tapılmadı.");

        server.IsActive = false;
        await _servers.SaveChangesAsync(cancellationToken);
    }
}
