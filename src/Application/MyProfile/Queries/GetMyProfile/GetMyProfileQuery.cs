using Application.MyProfile.Dtos.Response;
using MediatR;

namespace Application.MyProfile.Queries.GetMyProfile;

/// <summary>The signed-in user's own profile; null when the user no longer exists.</summary>
public record GetMyProfileQuery : IRequest<ProfileDto?>;
