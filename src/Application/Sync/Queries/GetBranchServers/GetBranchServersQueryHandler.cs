using Application.Common.Exceptions;
using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Sync.Dtos.Response;
using MediatR;

namespace Application.Sync.Queries.GetBranchServers;

public class GetBranchServersQueryHandler : IRequestHandler<GetBranchServersQuery, List<BranchServerResponse>>
{
    private readonly IBranchServerRepository _servers;
    private readonly ICurrentUserService _currentUser;

    public GetBranchServersQueryHandler(IBranchServerRepository servers, ICurrentUserService currentUser)
    {
        _servers = servers;
        _currentUser = currentUser;
    }

    public async Task<List<BranchServerResponse>> Handle(GetBranchServersQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsSuperAdmin)
            throw new BadRequestException("Bu əməliyyat yalnız platforma administratoru üçündür.");

        return await _servers.GetByCompanyAsync(request.CompanyId, cancellationToken);
    }
}
