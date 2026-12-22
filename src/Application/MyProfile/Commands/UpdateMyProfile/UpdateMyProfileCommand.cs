using Application.MyProfile.Dtos.Request;
using MediatR;

namespace Application.MyProfile.Commands.UpdateMyProfile;

public sealed record UpdateMyProfileCommand(UpdateMyProfileRequest Request) : IRequest;
