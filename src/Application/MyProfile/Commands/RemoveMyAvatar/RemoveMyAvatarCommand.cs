using MediatR;

namespace Application.MyProfile.Commands.RemoveMyAvatar;

/// <summary>False when the user no longer exists.</summary>
public record RemoveMyAvatarCommand : IRequest<bool>;
