using Application.Common.Interfaces;
using Application.MyProfile.Dtos.Response;
using MediatR;

namespace Application.MyProfile.Queries.GetMyProfile;

public class GetMyProfileQueryHandler : IRequestHandler<GetMyProfileQuery, ProfileDto?>
{
    private readonly IProfileService _profiles;
    private readonly IAuthenticatedUserAccessor _userAccessor;

    public GetMyProfileQueryHandler(IProfileService profiles, IAuthenticatedUserAccessor userAccessor)
    {
        _profiles = profiles;
        _userAccessor = userAccessor;
    }

    public async Task<ProfileDto?> Handle(GetMyProfileQuery query, CancellationToken ct)
        => await _profiles.GetAsync(await _userAccessor.ResolveUserIdAsync(ct), ct);
}
