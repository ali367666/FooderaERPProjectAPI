using Application.Common.Interfaces;
using MediatR;

namespace Application.MyProfile.Commands.UpdateMyProfile;

public class UpdateMyProfileCommandHandler : IRequestHandler<UpdateMyProfileCommand>
{
    private readonly IProfileService _profiles;
    private readonly IAuthenticatedUserAccessor _userAccessor;

    public UpdateMyProfileCommandHandler(IProfileService profiles, IAuthenticatedUserAccessor userAccessor)
    {
        _profiles = profiles;
        _userAccessor = userAccessor;
    }

    public async Task Handle(UpdateMyProfileCommand command, CancellationToken ct)
        => await _profiles.UpdateAsync(await _userAccessor.ResolveUserIdAsync(ct), command.Request, ct);
}
