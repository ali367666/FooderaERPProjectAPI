using Application.Auth.Dtos.Responce;
using Domain.Entities;

namespace Application.Common.Interfaces.Abstracts.İnterfaces;

public interface IJwtTokenService
{
    Task<LoginResponse> CreateTokenAsync(
        Domain.Entities.User user,
        IEnumerable<string> permissions,
        IEnumerable<string>? roles = null,
        string? ipAddress = null);
    /// <summary>What a token of this account would say: who they are, their roles and what they may do.</summary>
    Task<List<System.Security.Claims.Claim>> BuildClaimsAsync(
        Domain.Entities.User user,
        IEnumerable<string> permissions,
        IEnumerable<string>? roles = null);
    string GenerateRefreshToken();
}