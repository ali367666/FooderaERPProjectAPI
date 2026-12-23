using Application.Auth.Dtos.Responce;

namespace Application.Common.Interfaces.Abstracts.Services;

public interface IAuthTokenIssuer
{
    Task<LoginResponse> IssueForUserAsync(Domain.Entities.User user, string? ipAddress, CancellationToken cancellationToken);

    /// <summary>The same claims a sign-in would give, without issuing a token.</summary>
    Task<List<System.Security.Claims.Claim>> ClaimsForAsync(Domain.Entities.User user, CancellationToken cancellationToken);
}
