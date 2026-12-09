using Application.Auth.Dtos.Responce;
using Application.Common.Interfaces.Abstracts.Repositories;
using Application.Common.Interfaces.Abstracts.Services;
using Application.Common.Helpers;
using Application.Common.Responce;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Application.Auth.Commands.PosLogin;

public sealed class PosLoginCommandHandler
    : IRequestHandler<PosLoginCommand, BaseResponse<LoginResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IStaffCodeResolver _staffCodeResolver;
    private readonly IWorkstationRepository _workstationRepository;
    private readonly ICompanySettingsRepository _companySettingsRepository;
    private readonly UserManager<Domain.Entities.User> _userManager;
    private readonly IAuthTokenIssuer _authTokenIssuer;
    private readonly IPosLoginThrottle _throttle;
    private readonly IKnownPosTerminalRepository _knownTerminals;
    private readonly ILogger<PosLoginCommandHandler> _logger;

    public PosLoginCommandHandler(
        IUserRepository userRepository,
        IStaffCodeResolver staffCodeResolver,
        IWorkstationRepository workstationRepository,
        ICompanySettingsRepository companySettingsRepository,
        UserManager<Domain.Entities.User> userManager,
        IAuthTokenIssuer authTokenIssuer,
        IPosLoginThrottle throttle,
        IKnownPosTerminalRepository knownTerminals,
        ILogger<PosLoginCommandHandler> logger)
    {
        _userRepository = userRepository;
        _staffCodeResolver = staffCodeResolver;
        _workstationRepository = workstationRepository;
        _companySettingsRepository = companySettingsRepository;
        _userManager = userManager;
        _authTokenIssuer = authTokenIssuer;
        _throttle = throttle;
        _knownTerminals = knownTerminals;
        _logger = logger;
    }

    public async Task<BaseResponse<LoginResponse>> Handle(PosLoginCommand request, CancellationToken cancellationToken)
    {
        var dto = request.Request;

        var settings = await _companySettingsRepository.GetByCompanyIdAsync(dto.CompanyId, cancellationToken);
        if (settings?.OpeningTime is { } openingTime && BusinessTime.Now.TimeOfDay < openingTime)
        {
            _logger.LogInformation(
                "POS login blocked before opening time. CompanyId: {CompanyId}, OpeningTime: {OpeningTime}",
                dto.CompanyId, openingTime);
            return BaseResponse<LoginResponse>.Fail($"Filial hələ açılmayıb. Açılış vaxtı: {openingTime:hh\\:mm}.");
        }

        var terminal = CleanTerminalId(dto.TerminalId);
        var known = terminal is not null && await IsKnownAsync(dto.CompanyId, terminal, cancellationToken);
        if (!_throttle.TryBegin(dto.CompanyId, request.IpAddress, terminal, known))
        {
            _logger.LogWarning("POS login refused. Too many wrong attempts. CompanyId: {CompanyId}, Ip: {Ip}", dto.CompanyId, request.IpAddress);
            return BaseResponse<LoginResponse>.Fail("Çox sayda səhv cəhd. 5 dəqiqə sonra yenidən yoxlayın.");
        }

        var user = !string.IsNullOrWhiteSpace(dto.Code)
            ? await HandleCodeLoginAsync(dto.CompanyId, dto.Code, cancellationToken)
            : await HandleRfidLoginAsync(dto.CompanyId, dto.RfidCardId!, cancellationToken);

        if (user is null)
        {
            return BaseResponse<LoginResponse>.Fail("Kod və ya kart yanlışdır.");
        }

        // A user with no branch of their own (head office / company-wide) may sign in at any branch's terminal; a branch user only at their own.
        if (dto.RestaurantId.HasValue && user.RestaurantId.HasValue && user.RestaurantId != dto.RestaurantId)
        {
            _logger.LogWarning("POS login failed. Restaurant mismatch for user {UserId}", user.Id);
            return BaseResponse<LoginResponse>.Fail("Kod və ya kart yanlışdır.");
        }

        // The company SuperAdmin (the platform team's account) may use the POS even if it was created without front office access.
        var mayUsePos = user.CanAccessFrontOffice
            || (await _userManager.GetRolesAsync(user)).Contains(Domain.Constants.AppRoles.CompanySuperAdmin);
        if (!user.IsActive || !mayUsePos)
        {
            _logger.LogWarning("POS login failed. User {UserId} inactive or lacks front office access", user.Id);
            return BaseResponse<LoginResponse>.Fail("Kod və ya kart yanlışdır.");
        }

        _throttle.Succeeded(dto.CompanyId, request.IpAddress, terminal, known);
        await _userManager.ResetAccessFailedCountAsync(user);

        if (dto.WorkstationId is > 0)
            await _workstationRepository.TouchLastSeenAsync(dto.WorkstationId.Value, dto.CompanyId, cancellationToken);

        var tokenResponse = await _authTokenIssuer.IssueForUserAsync(user, request.IpAddress, cancellationToken);

        // After the tokens are saved, so a failure here costs nothing but the memory of this device.
        if (terminal is not null)
            await RememberAsync(dto.CompanyId, terminal, user.Id, cancellationToken);

        _logger.LogInformation("POS login successful for user {UserId}", user.Id);

        return BaseResponse<LoginResponse>.Ok(tokenResponse, "Login successful");
    }

    private static string? CleanTerminalId(string? id)
    {
        id = id?.Trim();
        if (string.IsNullOrEmpty(id))
            return null;

        return id.Length > 64 ? id[..64] : id;
    }

    // Knowing the device only protects it from other people's guesses, so trouble here never stops a sign-in.
    private async Task<bool> IsKnownAsync(int companyId, string terminal, CancellationToken cancellationToken)
    {
        try
        {
            return await _knownTerminals.IsKnownAsync(companyId, terminal, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Known POS terminal could not be read. CompanyId: {CompanyId}", companyId);
            return false;
        }
    }

    private async Task RememberAsync(int companyId, string terminal, int userId, CancellationToken cancellationToken)
    {
        try
        {
            await _knownTerminals.RememberAsync(companyId, terminal, userId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Known POS terminal could not be saved. CompanyId: {CompanyId}", companyId);
        }
    }

    private Task<Domain.Entities.User?> HandleCodeLoginAsync(int companyId, string submittedCode, CancellationToken cancellationToken)
        => _staffCodeResolver.ResolveAsync(companyId, submittedCode, cancellationToken);

    private async Task<Domain.Entities.User?> HandleRfidLoginAsync(int companyId, string rfidCardId, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByRfidCardIdAsync(rfidCardId, cancellationToken);
        if (user is null || user.CompanyId != companyId)
        {
            _logger.LogWarning("POS login failed. No matching RFID card for CompanyId {CompanyId}", companyId);
            return null;
        }

        return user;
    }
}
