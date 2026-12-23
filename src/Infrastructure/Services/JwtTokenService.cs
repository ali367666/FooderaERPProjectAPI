using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Application.Auth.Dtos.Responce;
using Application.Common.Interfaces.Abstracts.İnterfaces;
using Application.Common.Interfaces.Abstracts.Repositories;
using Domain.Constants;
using Domain.Entities;
using Infrastructure.Persistence.Context;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using Application.Common.Helpers;

namespace Infrastructure.Services;

public class JwtTokenService : IJwtTokenService
{
    private readonly IConfiguration _configuration;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly AppDbContext _dbContext;

    public JwtTokenService(
        IConfiguration configuration,
        IRefreshTokenRepository refreshTokenRepository,
        AppDbContext dbContext)
    {
        _configuration = configuration;
        _refreshTokenRepository = refreshTokenRepository;
        _dbContext = dbContext;
    }

    /// <summary>A lifetime from the settings; a missing or unusable one keeps the default.</summary>
    private int Minutes(string key, int fallback)
        => int.TryParse(_configuration[key], out var minutes) && minutes > 0 ? minutes : fallback;

    public async Task<LoginResponse> CreateTokenAsync(
        User user,
        IEnumerable<string> permissions,
        IEnumerable<string>? roles = null,
        string? ipAddress = null)
    {
        var accessTokenExpiration = DateTime.UtcNow.AddMinutes(Minutes("Jwt:ExpirationMinutes", 15));
        var refreshTokenExpiration = DateTime.UtcNow.AddMinutes(Minutes("Jwt:RefreshExpirationMinutes", 7 * 24 * 60));

        var claims = await BuildClaimsAsync(user, permissions, roles);
        var effectivePermissions = claims.Where(x => x.Type == "Permission").Select(x => x.Value).ToList();
        var roleList = claims.Where(x => x.Type == ClaimTypes.Role).Select(x => x.Value).ToList();

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_configuration["Jwt:Secret"]!));

        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwtToken = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: accessTokenExpiration,
            signingCredentials: credentials
        );

        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwtToken);

        var refreshTokenValue = GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            Token = SecretTokenHash.Of(refreshTokenValue),
            ExpiresAt = refreshTokenExpiration,
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = ipAddress,
            IsRevoked = false
        };

        await _refreshTokenRepository.AddAsync(refreshToken, CancellationToken.None);
        await _refreshTokenRepository.SaveChangesAsync(CancellationToken.None);

        return new LoginResponse
        {
            AccessToken = accessToken,
            AccessTokenExpiration = accessTokenExpiration,
            RefreshToken = refreshTokenValue,
            RefreshTokenExpiration = refreshTokenExpiration,
            Roles = roleList,
            Permissions = effectivePermissions
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    public async Task<List<Claim>> BuildClaimsAsync(
        User user,
        IEnumerable<string> permissions,
        IEnumerable<string>? roles = null)
    {
        var idStr = user.Id.ToString();
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, idStr),
            new Claim("sub", idStr),
            new Claim("uid", idStr),
            new Claim(ClaimTypes.Name, user.UserName ?? string.Empty),
            new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
            new Claim("companyId", user.CompanyId.ToString()),
            new Claim("restaurantId", user.RestaurantId?.ToString() ?? string.Empty),
            // Where the account may sign in is the account's own setting, not its permissions: the website reads this to keep
            // a POS-only account out of the admin panel however many permissions it was given.
            new Claim("adminPanel", user.CanAccessAdminPanel ? "1" : "0")
        };

        var effectivePermissions = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);
        var roleList = roles?
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();

        if (roleList.Count > 0)
        {
            // Role names are only unique within a company (or globally, for the null-CompanyId
            // SuperAdmin/template roles) — matching by name alone would also pull in another
            // tenant's same-named role and its permissions.
            var roleIds = await _dbContext.Roles
                .AsNoTracking()
                .Where(x => roleList.Contains(x.Name!) && (x.CompanyId == user.CompanyId || x.CompanyId == null))
                .Select(x => x.Id)
                .ToListAsync();

            if (roleIds.Count > 0)
            {
                var rolePermissions = await _dbContext.RolePermissions
                    .AsNoTracking()
                    .Where(x => roleIds.Contains(x.RoleId))
                    .Select(x => x.Permission.Name)
                    .ToListAsync();

                foreach (var permission in rolePermissions)
                    effectivePermissions.Add(permission);
            }
        }

        // Ceiling: inside a company nobody — the company SuperAdmin included — can hold a
        // permission the platform SuperAdmin removed from the shared CompanySuperAdmin template.
        var isPlatformSuperAdmin = roleList.Contains(AppRoles.SuperAdmin, StringComparer.OrdinalIgnoreCase);
        HashSet<string>? ceilingSet = null;
        if (!isPlatformSuperAdmin)
        {
            var templateNormalized = AppRoles.CompanySuperAdmin.ToUpperInvariant();
            var templateRoleId = await _dbContext.Roles
                .AsNoTracking()
                .Where(r => r.CompanyId == null && r.NormalizedName == templateNormalized)
                .Select(r => (int?)r.Id)
                .FirstOrDefaultAsync();

            if (templateRoleId is not null)
            {
                var ceiling = await _dbContext.RolePermissions
                    .AsNoTracking()
                    .Where(x => x.RoleId == templateRoleId)
                    .Select(x => x.Permission.Name)
                    .ToListAsync();
                effectivePermissions.IntersectWith(ceiling);
                ceilingSet = new HashSet<string>(ceiling, StringComparer.OrdinalIgnoreCase);
            }
        }

        // This person's own grants and removals on top of the roles (none unless set on the employee form).
        var own = await _dbContext.UserPermissions
            .AsNoTracking()
            .Where(x => x.UserId == user.Id)
            .Select(x => new { x.Permission.Name, x.IsGranted })
            .ToListAsync();
        if (own.Count > 0)
        {
            UserPermissionRules.Apply(
                effectivePermissions,
                own.Where(x => x.IsGranted).Select(x => x.Name),
                own.Where(x => !x.IsGranted).Select(x => x.Name),
                ceilingSet);
        }

        // After the ceiling, so the derived permission follows what the user really ends up with.
        ReceiptPermissionRules.Apply(effectivePermissions);

        foreach (var permission in effectivePermissions.Distinct())
        {
            claims.Add(new Claim("Permission", permission));
        }

        if (roleList.Count > 0)
        {
            foreach (var role in roleList)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
                claims.Add(new Claim("role", role));
            }
        }

        return claims;
    }

    public string GenerateRefreshToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(randomBytes);
    }
}