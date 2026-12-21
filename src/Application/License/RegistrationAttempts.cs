using Application.Common.Exceptions;
using Application.Common.Interfaces.Abstracts.Services;

namespace Application.License;

internal static class RegistrationAttempts
{
    /// <summary>
    /// Runs one attempt to enter a key: refused while locked, and the third wrong one locks. Every wrong key is reported.
    /// </summary>
    public static async Task<T> RunAsync<T>(IRegistrationThrottle throttle, ISecurityAlert alert, string? ipAddress,
        Func<Task<T>> attempt, CancellationToken cancellationToken)
    {
        if (throttle.TryBegin(ipAddress) is { } locked)
            throw new TooManyAttemptsException(locked);

        try
        {
            var result = await attempt();
            throttle.Succeeded(ipAddress);
            return result;
        }
        catch (BadRequestException ex)
        {
            var now = throttle.LockedFor(ipAddress);
            await alert.ReportAsync(now is null
                    ? $"Səhv monitor / lisenziya açarı daxil edildi ({ex.Message})"
                    : "Monitor / lisenziya açarı 3 dəfə səhv daxil edildi, kompüter 1 saatlıq kilidləndi",
                ipAddress, cancellationToken);
            if (now is { } wait)
                throw new TooManyAttemptsException(wait);
            throw;
        }
    }
}
