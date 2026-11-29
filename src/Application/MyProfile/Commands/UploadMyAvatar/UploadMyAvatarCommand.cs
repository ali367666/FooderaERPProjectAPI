using MediatR;

namespace Application.MyProfile.Commands.UploadMyAvatar;

/// <summary>Returns the address of the new photo; null when the user no longer exists.</summary>
public record UploadMyAvatarCommand(Stream Content, string Extension, string ContentType) : IRequest<string?>;
