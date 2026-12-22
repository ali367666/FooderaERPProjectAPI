using Application.MyProfile.Dtos.Request;
using Application.MyProfile.Dtos.Response;

namespace Application.Common.Interfaces;

/// <summary>The signed-in user's own profile. Callers pass only the user id taken from the token.</summary>
public interface IProfileService
{
    Task<ProfileDto?> GetAsync(int userId, CancellationToken cancellationToken);

    /// <summary>Sets (or, with null, removes) the profile photo. False when the user does not exist.</summary>
    Task<bool> SetAvatarAsync(int userId, string? avatarUrl, CancellationToken cancellationToken);

    Task UpdateAsync(int userId, UpdateMyProfileRequest request, CancellationToken cancellationToken);

    /// <summary>Only for accounts that sign in with a password, and only with the current one.</summary>
    Task ChangePasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken cancellationToken);
}
