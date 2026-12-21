namespace Application.Common.Interfaces.Abstracts.Services;

/// <summary>
/// Limits how many wrong codes or cards may be tried at the POS sign-in. A wrong code belongs to nobody, so no account can be locked for
/// it; the attempts are counted for the terminal they are typed on, so one terminal's mistakes do not stop the others.
/// </summary>
public interface IPosLoginThrottle
{
    /// <summary>Counts an attempt before it is checked, so many sent at once cannot slip through. False: a limit is reached.</summary>
    /// <param name="known">The terminal has signed in before: only its own limit applies.</param>
    bool TryBegin(int companyId, string? ipAddress, string? terminal, bool known);

    /// <summary>How long the sign-in is closed for; null when it is open.</summary>
    TimeSpan? LockedFor(int companyId, string? ipAddress, string? terminal, bool known);

    /// <summary>The attempt was right: it does not count.</summary>
    void Succeeded(int companyId, string? ipAddress, string? terminal, bool known);
}
