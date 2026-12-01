using Application.Common.Interfaces;
using MediatR;

namespace Application.MyProfile.Commands.RemoveMyAvatar;

public class RemoveMyAvatarCommandHandler : IRequestHandler<RemoveMyAvatarCommand, bool>
{
    private readonly IProfileService _profiles;
    private readonly IAuthenticatedUserAccessor _userAccessor;

    public RemoveMyAvatarCommandHandler(IProfileService profiles, IAuthenticatedUserAccessor userAccessor)
    {
        _profiles = profiles;
        _userAccessor = userAccessor;
    }

    public async Task<bool> Handle(RemoveMyAvatarCommand command, CancellationToken ct)
        => await _profiles.SetAvatarAsync(await _userAccessor.ResolveUserIdAsync(ct), null, ct);
}
