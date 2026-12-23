using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.UserCodes.Dtos.Response;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.UserCodes.Queries.GetUserCode;

public class GetUserCodeQueryHandler : IRequestHandler<GetUserCodeQuery, UserCodeResponse?>
{
    private readonly IIdentityAdminService _users;
    private readonly IAuthenticatedUserAccessor _userAccessor;
    private readonly ILogger<GetUserCodeQueryHandler> _logger;

    public GetUserCodeQueryHandler(
        IIdentityAdminService users, IAuthenticatedUserAccessor userAccessor, ILogger<GetUserCodeQueryHandler> logger)
    {
        _users = users;
        _userAccessor = userAccessor;
        _logger = logger;
    }

    public async Task<UserCodeResponse?> Handle(GetUserCodeQuery query, CancellationToken ct)
    {
        var viewer = await _userAccessor.ResolveUserIdAsync(ct);
        var response = await _users.GetUserCodeAsync(query.UserId, ct);
        if (response?.Code is not null)
            _logger.LogInformation("User {ViewerId} looked at the code of user {UserId}", viewer, query.UserId);
        return response;
    }
}
