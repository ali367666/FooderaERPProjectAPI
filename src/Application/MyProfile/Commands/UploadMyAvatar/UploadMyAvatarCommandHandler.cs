using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using MediatR;

namespace Application.MyProfile.Commands.UploadMyAvatar;

public class UploadMyAvatarCommandHandler : IRequestHandler<UploadMyAvatarCommand, string?>
{
    private readonly IProfileService _profiles;
    private readonly IAuthenticatedUserAccessor _userAccessor;
    private readonly IFileStorageService _files;

    public UploadMyAvatarCommandHandler(
        IProfileService profiles, IAuthenticatedUserAccessor userAccessor, IFileStorageService files)
    {
        _profiles = profiles;
        _userAccessor = userAccessor;
        _files = files;
    }

    public async Task<string?> Handle(UploadMyAvatarCommand command, CancellationToken ct)
    {
        var userId = await _userAccessor.ResolveUserIdAsync(ct);
        var url = await _files.UploadAsync(command.Content, "avatar" + command.Extension, command.ContentType, ct);
        return await _profiles.SetAvatarAsync(userId, url, ct) ? url : null;
    }
}
