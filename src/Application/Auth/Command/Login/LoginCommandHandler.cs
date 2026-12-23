using Application.Auth.Dtos.Responce;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Exceptions;
using Application.Common.Helpers;
using Application.Common.Interfaces;
using Application.Common.Responce;
using Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Application.Auth.Commands.Login;

public sealed class LoginCommandHandler
    : IRequestHandler<LoginCommand, BaseResponse<LoginResponse>>
{
    private readonly UserManager<Domain.Entities.User> _userManager;
    private readonly IAuthTokenIssuer _authTokenIssuer;
    private readonly IUserRepository _userRepository;
    private readonly IStaffSecretHasher _staff;
    private readonly ILoginThrottle _throttle;
    private readonly ISecurityAlert _alert;
    private readonly ILogger<LoginCommandHandler> _logger;

    public LoginCommandHandler(
        UserManager<Domain.Entities.User> userManager,
        IAuthTokenIssuer authTokenIssuer,
        ILogger<LoginCommandHandler> logger,
        IUserRepository userRepository,
        IStaffSecretHasher staff,
        ILoginThrottle throttle,
        ISecurityAlert alert)
    {
        _staff = staff;
        _throttle = throttle;
        _alert = alert;
        _userRepository = userRepository;
        _userManager = userManager;
        _authTokenIssuer = authTokenIssuer;
        _logger = logger;
    }

    public async Task<BaseResponse<LoginResponse>> Handle(
        LoginCommand request,
        CancellationToken cancellationToken)
    {
        if (_throttle.TryBegin(request.IpAddress) is { } locked)
            throw new TooManyAttemptsException(locked);

        var result = await SignInAsync(request, cancellationToken);
        if (result.Success)
        {
            _throttle.Succeeded(request.IpAddress);
        }
        else if (_throttle.LockedFor(request.IpAddress) is { } now)
        {
            await _alert.ReportAsync("Admin panel girişi: çox sayda səhv cəhd, kompüter 10 dəqiqəlik kilidləndi", request.IpAddress, cancellationToken);
            throw new TooManyAttemptsException(now);
        }

        return result;
    }

    private async Task<BaseResponse<LoginResponse>> SignInAsync(LoginCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Request;

        _logger.LogInformation("Login attempt for {EmailOrUserName}", dto.EmailOrUserName);

        var user = await _userManager.FindByEmailAsync(dto.EmailOrUserName);
        user ??= await _userManager.FindByNameAsync(dto.EmailOrUserName);

        // Not a user name: it may be a company code, which with the company SuperAdmin's code opens that company.
        var byCompanyCode = false;
        if (user is null)
        {
            user = await FindCompanySuperAdminAsync(dto.EmailOrUserName, dto.Password ?? "", cancellationToken);
            byCompanyCode = user is not null;
        }

        if (user is null)
        {
            _logger.LogWarning("Login failed. User not found for {EmailOrUserName}", dto.EmailOrUserName);
            return BaseResponse<LoginResponse>.Fail("İstifadəçi adı və ya parol yanlışdır.");
        }

        if (!user.IsActive)
        {
            _logger.LogWarning("Login failed. User account is disabled. UserId: {UserId}", user.Id);
            return BaseResponse<LoginResponse>.Fail("Bu hesab deaktiv edilib. Administratorla əlaqə saxlayın.");
        }

        var passwordValid = byCompanyCode || await IsValidCredentialAsync(user, dto.Password ?? "", cancellationToken);
        if (!passwordValid)
        {
            _logger.LogWarning("Login failed. Wrong password for user {UserId}", user.Id);
            return BaseResponse<LoginResponse>.Fail("İstifadəçi adı və ya parol yanlışdır.");
        }

        // Checked after the password so the answer never reveals which accounts exist.
        if (!user.CanAccessAdminPanel)
        {
            _logger.LogWarning("Login failed. User {UserId} has no admin panel access", user.Id);
            return BaseResponse<LoginResponse>.Fail("Bu hesabın idarə panelinə girişi yoxdur — POS-a kodla daxil olun.");
        }

        var tokenResponse = await _authTokenIssuer.IssueForUserAsync(user, request.IpAddress, cancellationToken);

        _logger.LogInformation("Login successful for user {UserId}", user.Id);

        return BaseResponse<LoginResponse>.Ok(tokenResponse, "Login successful");
    }

    private async Task<Domain.Entities.User?> FindCompanySuperAdminAsync(
        string companyCode, string submitted, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(companyCode) || string.IsNullOrWhiteSpace(submitted))
            return null;

        var accounts = await _userRepository.GetCompanySuperAdminsByCompanyCodeAsync(companyCode.Trim(), cancellationToken);
        foreach (var account in accounts)
        {
            if (await _userManager.IsLockedOutAsync(account))
                continue;

            if (await _staff.HashAsync(account.CompanyId, submitted, cancellationToken) == account.Code)
            {
                await _userManager.ResetAccessFailedCountAsync(account);
                return account;
            }

            // Company codes are easy to guess, so every miss counts towards the lockout.
            await _userManager.AccessFailedAsync(account);
        }

        return null;
    }

    /// <summary>
    /// Company staff sign in to the admin panel with their staff code alone (the same code as on the POS, no date added).
    /// The platform SuperAdmin — and older accounts that have no code yet — keep using their real password.
    /// </summary>
    private async Task<bool> IsValidCredentialAsync(
        Domain.Entities.User user, string submitted, CancellationToken cancellationToken)
    {
        if (await _userManager.IsLockedOutAsync(user))
        {
            _logger.LogWarning("Login failed. User {UserId} is locked out", user.Id);
            return false;
        }

        var roles = await _userManager.GetRolesAsync(user);
        var usesPassword = string.IsNullOrEmpty(user.Code)
            || roles.Any(r => string.Equals(r, AppRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase));
        var valid = usesPassword
            ? await _userManager.CheckPasswordAsync(user, submitted)
            : await _staff.HashAsync(user.CompanyId, submitted, cancellationToken) == user.Code;

        if (valid)
        {
            await _userManager.ResetAccessFailedCountAsync(user);
            return true;
        }

        // Passwords and codes alike: lockout after repeated misses, so neither can be guessed endlessly.
        await _userManager.AccessFailedAsync(user);
        return false;
    }
}
