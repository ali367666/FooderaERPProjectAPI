using Application.Common.Interfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using MediatR;

namespace Application.MyProfile.Commands.ChangeMyPassword;

public class ChangeMyPasswordCommandHandler : IRequestHandler<ChangeMyPasswordCommand>
{
    private readonly IProfileService _profiles;
    private readonly IAuthenticatedUserAccessor _userAccessor;
    private readonly IRefreshTokenRepository _refreshTokens;

    public ChangeMyPasswordCommandHandler(
        IProfileService profiles, IAuthenticatedUserAccessor userAccessor, IRefreshTokenRepository refreshTokens)
    {
        _profiles = profiles;
        _userAccessor = userAccessor;
        _refreshTokens = refreshTokens;
    }

    public async Task Handle(ChangeMyPasswordCommand command, CancellationToken ct)
    {
        var userId = await _userAccessor.ResolveUserIdAsync(ct);
        await _profiles.ChangePasswordAsync(
            userId, command.Request.CurrentPassword, command.Request.NewPassword, ct);

        // Whoever else is signed in with the old password has to sign in again.
        foreach (var token in await _refreshTokens.GetActiveTokensByUserIdAsync(userId, ct))
        {
            token.IsRevoked = true;
            token.RevokedAt = DateTime.UtcNow;
            _refreshTokens.Update(token);
        }
        await _refreshTokens.SaveChangesAsync(ct);
    }
}
